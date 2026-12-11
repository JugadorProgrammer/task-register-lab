import argparse, json, os, socket, sqlite3, subprocess, tempfile, time
from concurrent.futures import ThreadPoolExecutor
from contextlib import closing
from datetime import datetime
from pathlib import Path
from threading import Barrier
from urllib.error import HTTPError, URLError
from urllib.request import ProxyHandler, Request, build_opener
from uuid import uuid4

def run(dotnet, assembly):
    with socket.socket() as sock:
        sock.bind(("127.0.0.1", 0))
        port = sock.getsockname()[1]
    url = f"http://127.0.0.1:{port}"
    def request(path, title=None):
        data = json.dumps({"title": title}).encode() if title is not None else None
        headers = {"Content-Type": "application/json"} if data is not None else {}
        try:
            response = build_opener(ProxyHandler({})).open(Request(url + path, data=data, headers=headers), timeout=12)
        except HTTPError as error:
            response = error
        with response:
            return response.status, json.load(response)
    with tempfile.TemporaryDirectory() as directory:
        db = Path(directory) / "tasks.db"
        env = os.environ | {"ASPNETCORE_ENVIRONMENT": "Production",
                            "TaskRegister__DatabasePath": str(db), "TaskRegister__Port": str(port)}
        with tempfile.TemporaryFile() as logs:
            process = subprocess.Popen([dotnet, str(assembly)], env=env, stdout=logs, stderr=logs)
            try:
                for _ in range(150):
                    if process.poll() is not None:
                        break
                    try:
                        if request("/health")[0] == 200:
                            break
                    except URLError:
                        time.sleep(0.1)
                else:
                    logs.seek(0)
                    raise RuntimeError(logs.read().decode(errors="replace"))
                title = "Сверить файл 'tasks.db'"
                created, item = request("/tasks", title)
                status, content = request("/tasks/" + item["id"])
                with closing(sqlite3.connect(db)) as sql:
                    stored = sql.execute("SELECT title FROM tasks WHERE id=?", (item["id"],)).fetchone()[0]
                    assert created == 201 and status == 200 and content == item and stored == item["title"] == title
                    with sql:
                        sql.executemany("INSERT INTO tasks (id,title) VALUES (?,?)",
                                        ((str(uuid4()), f"Запись {i}") for i in range(998)))
                    before = sql.execute("SELECT COUNT(*) FROM tasks").fetchone()[0]
                    ready = Barrier(4)
                    def create(i):
                        ready.wait(timeout=6)
                        return request("/tasks", f"Проверка {i}")[0]
                    with ThreadPoolExecutor(max_workers=4) as pool:
                        statuses = sorted(pool.map(create, range(4)))
                    after = sql.execute("SELECT COUNT(*) FROM tasks").fetchone()[0]
                assert (before, statuses, after) == (999, [201, 409, 409, 409], 1000)
                return {"date": datetime.now().astimezone().isoformat(),
                        "title_round_trip": {"title": title, "create_status": created, "read_status": status,
                                             "title_from_sqlite": stored, "matched": True},
                        "capacity": {"count_before": before, "parallel_requests": 4,
                                     "statuses": statuses, "count_after": after}}
            finally:
                process.terminate()
                try:
                    process.wait(timeout=5)
                except subprocess.TimeoutExpired:
                    process.kill()
                    process.wait()

if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("assembly", type=Path)
    parser.add_argument("--dotnet", default="dotnet")
    args = parser.parse_args()
    print(json.dumps(run(args.dotnet, args.assembly.resolve()), ensure_ascii=False, indent=2))
