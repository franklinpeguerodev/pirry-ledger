"""Reproduce los hallazgos en la versión histórica de Asignación 3.

El guion usa ViewSalesSummary, retirado de la API vigente.
"""

import argparse
import concurrent.futures
import json
from pathlib import Path
import re
import secrets
import subprocess
import time
import urllib.error
import urllib.request
import uuid


ROOT = Path(__file__).resolve().parents[2]
COMPOSE = ["docker", "compose", "--env-file", str(ROOT / ".env.example")]
BASE_URL = "http://127.0.0.1:8090"


def example_values():
    values = {}
    for line in (ROOT / ".env.example").read_text().splitlines():
        line = line.strip()
        if line and not line.startswith("#") and "=" in line:
            key, value = line.split("=", 1)
            values[key] = value.strip().strip('"').strip("'")
    return values


def request(method, path, data=None, token=None):
    headers = {"Content-Type": "application/json"}
    if token:
        headers["Authorization"] = "Bearer " + token
    body = None if data is None else json.dumps(data).encode()
    message = urllib.request.Request(BASE_URL + path, body, headers, method=method)
    try:
        with urllib.request.urlopen(message, timeout=30) as response:
            return response.status, response.read().decode()
    except urllib.error.HTTPError as response:
        return response.code, response.read().decode()


def expect(method, path, data=None, token=None, status=200):
    actual, body = request(method, path, data, token)
    if actual != status:
        # La ruta de activación puede contener un token de un solo uso.
        raise RuntimeError(f"HTTP {actual} en {path.split('?')[0]}, se esperaba {status}.")
    return json.loads(body) if body else None


def mailpit(path):
    result = subprocess.run(
        COMPOSE + ["exec", "-T", "mailpit", "wget", "-qO-",
                   "http://localhost:8025/api/v1/" + path],
        capture_output=True, text=True, check=True, cwd=ROOT,
    )
    return json.loads(result.stdout)


def send_mail():
    result = subprocess.run(
        COMPOSE + ["exec", "-T", "app", "dotnet", "PirryLedger.Host.dll", "--send-mail"],
        capture_output=True, text=True, cwd=ROOT,
    )
    if result.returncode:
        raise RuntimeError("Falló la ejecución del enviador de correo de prueba.")


def create_user(admin):
    suffix = uuid.uuid4().hex[:12]
    branch = expect("POST", "/api/admin/branches", {
        "name": "A3 Auditoria " + suffix, "address": "Datos sinteticos de Asignacion 3",
    }, admin, 201)["id"]
    email = "audit-a3-" + suffix + "@example.test"
    password = secrets.token_urlsafe(24) + "aA1!"
    name = "A3 Auditoría & " + suffix
    user_id = expect("POST", "/api/admin/users", {
        "name": name, "email": email, "password": password, "branchId": branch,
    }, admin, 201)["id"]
    send_mail()
    activation = None
    for attempt in range(20):
        messages = mailpit("messages?limit=100")["messages"]
        matching = [message for message in messages
                    if any(address["Address"] == email for address in message["To"])]
        if matching:
            activation = mailpit("message/" + matching[0]["ID"])["Text"]
            break
        time.sleep(0.5)
    match = re.search(r"/activate\?token=([^\s<>]+)", activation or "")
    if match is None:
        raise RuntimeError("Mailpit no contiene la activación de la cuenta sintética.")
    expect("GET", "/activate?token=" + match.group(1))
    token = expect("POST", "/api/auth/login", {"email": email, "password": password})["token"]
    return {"id": user_id, "name": name, "token": token}


def create_request(user):
    return expect("POST", "/api/permissions/requests", {
        "requestedPermission": "ViewSalesSummary",
    }, user["token"], 202)["id"]


def encoding_case(admin, user):
    create_request(user)
    send_mail()
    internal = expect("GET", "/api/notifications", token=admin)
    notification = next(item for item in internal if user["name"] in item["body"])
    texts = []
    for message in mailpit("messages?limit=100")["messages"]:
        if message["Subject"] == notification["subject"]:
            text = mailpit("message/" + message["ID"])["Text"]
            if user["name"].split()[-1] in text:
                texts.append(text.strip())
    return {"hallazgo": "H-01", "bandeja": notification["body"], "correos": texts}


def dates_case(admin):
    paths = ["/api/reports/permission-requests", "/api/reports/business/sales"]
    results = []
    for path in paths:
        query = "?from=02%2F11%2F2026&to=02%2F12%2F2026"
        if path.endswith("/sales"):
            query += "&grouping=Day"
        status, body = request("GET", path + query, token=admin)
        data = json.loads(body)
        results.append({"ruta": path + query, "http": status,
                        "desde": data.get("from"), "hasta": data.get("to")})
    return {"hallazgo": "H-02", "consultas": results}


def database(values, sql):
    return COMPOSE + ["exec", "-T", "db", "psql", "-U", values["POSTGRES_USER"],
                      "-d", values["POSTGRES_DB"], "-v", "ON_ERROR_STOP=1", "-Atc", sql]


def grants_case(admin, user, values):
    ids = [create_request(user), create_request(user)]
    sql = ("BEGIN; LOCK TABLE per_permission_grants IN SHARE MODE; "
           "SELECT pg_sleep(8); COMMIT;")
    # El bloqueo temporal permite que ambas aprobaciones lean antes de insertar.
    lock = subprocess.Popen(database(values, sql), stdout=subprocess.PIPE,
                            stderr=subprocess.PIPE, text=True, cwd=ROOT)
    try:
        wait_for_locks(values, "granted AND mode = 'ShareLock'", 1)
        with concurrent.futures.ThreadPoolExecutor(max_workers=2) as pool:
            pending = [pool.submit(request, "POST",
                                   "/api/permissions/requests/" + item + "/approve",
                                   token=admin) for item in ids]
            wait_for_locks(values, "NOT granted AND mode = 'RowExclusiveLock'", 2)
            responses = [future.result() for future in pending]
        lock.wait(timeout=15)
    finally:
        if lock.poll() is None:
            lock.terminate()
            lock.wait(timeout=10)
    own = expect("GET", "/api/permissions/requests/mine", token=user["token"])
    states = [{"id": item["id"], "estado": item["state"]}
              for item in own if item["id"] in ids]
    retries = []
    for request_id, (status, body) in zip(ids, responses):
        if status != 204:
            repeated, _ = request("POST", "/api/permissions/requests/" + request_id + "/approve", token=admin)
            retries.append({"id": request_id, "http": repeated})
    return {"hallazgo": "H-03", "solicitudes": ids, "respuestas": responses,
            "estados_antes_del_reintento": states, "reintentos": retries}


def wait_for_locks(values, predicate, count):
    sql = ("SELECT count(*) FROM pg_locks WHERE relation = "
           "'per_permission_grants'::regclass AND " + predicate)
    deadline = time.monotonic() + 4
    while time.monotonic() < deadline:
        result = subprocess.run(database(values, sql), capture_output=True,
                                text=True, check=True, cwd=ROOT)
        if int(result.stdout.strip()) >= count:
            return
        time.sleep(0.05)
    raise RuntimeError("Las operaciones no alcanzaron el punto de sincronización de la prueba.")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--case", choices=["encoding", "dates", "grants", "all"], default="all")
    args = parser.parse_args()
    values = example_values()
    admin = expect("POST", "/api/auth/login", {
        "email": values["PIRRY_LEDGER_FIRST_ADMIN_EMAIL"],
        "password": values["PIRRY_LEDGER_FIRST_ADMIN_PASSWORD"],
    })["token"]
    results = []
    if args.case in ("dates", "all"):
        results.append(dates_case(admin))
    if args.case in ("encoding", "grants", "all"):
        user = create_user(admin)
        if args.case in ("encoding", "all"):
            results.append(encoding_case(admin, user))
        if args.case in ("grants", "all"):
            results.append(grants_case(admin, user, values))
    print(json.dumps(results, ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
