import argparse
import json
import os
import socket
import subprocess
import tempfile
import time
from datetime import datetime
from pathlib import Path
from urllib.error import HTTPError, URLError
from urllib.request import ProxyHandler, Request, build_opener


def run_checks(dotnet, assembly):
    with socket.socket() as sock:
        sock.bind(('127.0.0.1', 0))
        port = sock.getsockname()[1]
    base_url = f'http://127.0.0.1:{port}'
    opener = build_opener(ProxyHandler({}))
    results = []

    def call(method, path, body=None, media_type='application/json'):
        data = json.dumps(body, ensure_ascii=False).encode() if isinstance(body, dict) else body
        req = Request(base_url + path, data=data, method=method)
        if data is not None:
            req.add_header('Content-Type', media_type)
        try:
            response = opener.open(req, timeout=3)
        except HTTPError as error:
            response = error
        with response:
            content = response.read()
            payload = json.loads(content) if content and 'json' in response.headers.get('Content-Type', '') else None
            return response.status, payload, response.headers

    def check(name, method, path, expected, body=None, media_type='application/json', matches=lambda data, headers: True):
        status, content, headers = call(method, path, body, media_type)
        assert status == expected, (name, expected, status)
        assert matches(content, headers), (name, content)
        results.append({'scenario': name, 'method': method, 'path': path, 'expected': expected, 'observed': status})
        return content, headers

    with tempfile.TemporaryDirectory(prefix='task-register-') as temporary:
        env = os.environ | {
            'ASPNETCORE_ENVIRONMENT': 'Production',
            'TaskRegister__Port': str(port),
            'TaskRegister__DatabasePath': str(Path(temporary) / 'tasks.db'),
        }
        log = Path(temporary) / 'server.log'
        with log.open('wb') as stream:
            def start():
                process = subprocess.Popen([dotnet, str(assembly)], env=env, stdout=stream, stderr=stream)
                deadline = time.monotonic() + 15
                while process.poll() is None and time.monotonic() < deadline:
                    try:
                        if call('GET', '/health')[0] == 200:
                            return process
                    except URLError:
                        pass
                    time.sleep(0.1)
                stop(process)
                raise RuntimeError(log.read_text(errors='replace'))

            def stop(process):
                if process.poll() is None:
                    process.terminate()
                    try:
                        process.wait(timeout=5)
                    except subprocess.TimeoutExpired:
                        process.kill()
                        process.wait()

            process = start()
            try:
                check('Готовность API', 'GET', '/health', 200, matches=lambda data, h: data == {'status': 'ok'})
                check('Пустой реестр', 'GET', '/tasks', 200, matches=lambda data, h: data == [])
                check('Защитные заголовки JSON', 'GET', '/tasks', 200, matches=lambda data, h: (
                    h.get('Cache-Control') == 'no-store' and h.get('X-Content-Type-Options') == 'nosniff'
                    and h.get('Server') is None))
                created, headers = check('Создание задачи', 'POST', '/tasks', 201,
                    {'title': '  Проверить сборку  '}, matches=lambda data, h: (
                        data.get('title') == 'Проверить сборку' and data.get('done') is False
                        and h.get('Location') == f"/tasks/{data['id']}"))
                item = headers['Location']
                check('Чтение созданной задачи', 'GET', item, 200, matches=lambda data, h: data == created)
                check('Список после создания', 'GET', '/tasks', 200, matches=lambda data, h: data == [created])
                check('Завершение задачи', 'PUT', item + '/completion', 200, matches=lambda data, h: data['done'] is True)
                check('Повторное завершение', 'PUT', item + '/completion', 200, matches=lambda data, h: data['done'] is True)
                title_with_quotes = "Сверить файл 'tasks.db'"
                quoted, quoted_headers = check('Название с апострофами', 'POST', '/tasks', 201,
                    {'title': title_with_quotes}, matches=lambda data, h: data['title'] == title_with_quotes)
                check('Чтение названия с апострофами', 'GET', quoted_headers['Location'], 200,
                    matches=lambda data, h: data == quoted)
                check('Несуществующий идентификатор', 'GET', '/tasks/00000000-0000-0000-0000-000000000000', 404)
                check('Пустое название', 'POST', '/tasks', 400, {'title': '  '})
                check('Название из 120 символов', 'POST', '/tasks', 201, {'title': 'Д' * 120},
                    matches=lambda data, h: len(data['title']) == 120)
                check('Название из 121 символа', 'POST', '/tasks', 400, {'title': 'Д' * 121})
                check('Превышение лимита тела 4096 байт', 'POST', '/tasks', 413, {'title': 'a' * 4200})
                check('Неподдерживаемый Content-Type', 'POST', '/tasks', 415, b'new task', 'text/plain')
            finally:
                stop(process)

            process = start()
            try:
                check('Сохранение задачи после перезапуска', 'GET', item, 200, matches=lambda data, h: (
                    data['id'] == created['id'] and data['done'] is True))
            finally:
                stop(process)
    return results


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('assembly', type=Path)
    parser.add_argument('--dotnet', default='dotnet')
    parser.add_argument('--output', type=Path, default=Path('http-results.json'))
    args = parser.parse_args()
    results = run_checks(args.dotnet, args.assembly.resolve())
    record = {'date': datetime.now().astimezone().isoformat(), 'passed': len(results), 'failed': 0, 'checks': results}
    args.output.write_text(json.dumps(record, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print(f'Пройдено сценариев: {len(results)}')
