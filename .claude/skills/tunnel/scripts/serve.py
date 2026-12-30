"""Small static server for the tunnels: gzip for code, JSON and text, never cache a file."""
import gzip
import mimetypes
import os
import posixpath
import sys
import threading
import urllib.parse
from email.utils import formatdate
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

if len(sys.argv) != 4:
    raise SystemExit("usage: serve.py PORT BIND ROOT")
PORT = int(sys.argv[1])
BIND = sys.argv[2]
ROOT = os.path.abspath(sys.argv[3])
COMPRESS = {'.wasm', '.js', '.json', '.html', '.css', '.txt', '.ttf', '.svg'}
_gz_cache = {}
_gz_lock = threading.Lock()


class Handler(BaseHTTPRequestHandler):
    protocol_version = 'HTTP/1.1'

    def _file(self):
        path = self.path.split('?', 1)[0].split('#', 1)[0]
        path = urllib.parse.unquote(path)
        if path.endswith('/'):
            path += 'index.html'
        rel = posixpath.normpath(path).lstrip('/')
        if rel.startswith('../') or rel == '..':
            return None
        full = os.path.normpath(os.path.join(ROOT, rel))
        if not full.startswith(ROOT + os.sep) or not os.path.isfile(full):
            return None
        return full

    def _send(self, head_only):
        full = self._file()
        if full is None:
            body = b'not found'
            self.send_response(404)
            self.send_header('Content-Type', 'text/plain; charset=utf-8')
            self.send_header('Content-Length', str(len(body)))
            self.send_header('Cache-Control', 'no-store')
            self.end_headers()
            if not head_only:
                self.wfile.write(body)
            return
        st = os.stat(full)
        ext = os.path.splitext(full)[1].lower()
        ctype = mimetypes.guess_type(full)[0] or 'application/octet-stream'
        if ctype.startswith('text/') or ctype == 'application/javascript':
            ctype += '; charset=utf-8'
        use_gz = ext in COMPRESS and 'gzip' in (self.headers.get('Accept-Encoding') or '').lower() and st.st_size > 256
        if use_gz:
            key = (full, st.st_mtime_ns, st.st_size)
            with _gz_lock:
                body = _gz_cache.get(key)
            if body is None:
                with open(full, 'rb') as f:
                    body = gzip.compress(f.read(), compresslevel=6)
                with _gz_lock:
                    _gz_cache[key] = body
        else:
            with open(full, 'rb') as f:
                body = f.read()
        self.send_response(200)
        self.send_header('Content-Type', ctype)
        self.send_header('Content-Length', str(len(body)))
        self.send_header('Last-Modified', formatdate(st.st_mtime, usegmt=True))
        self.send_header('Cache-Control', 'no-store, no-cache, must-revalidate, max-age=0')
        self.send_header('Pragma', 'no-cache')
        self.send_header('Expires', '0')
        self.send_header('Vary', 'Accept-Encoding')
        if use_gz:
            self.send_header('Content-Encoding', 'gzip')
        self.end_headers()
        if not head_only:
            self.wfile.write(body)

    def do_GET(self):
        self._send(False)

    def do_HEAD(self):
        self._send(True)

    def handle(self):
        try:
            super().handle()
        except (ConnectionError, TimeoutError):
            pass


class Server(ThreadingHTTPServer):
    request_queue_size = 256
    daemon_threads = True
    allow_reuse_address = True


with Server((BIND, PORT), Handler) as http:
    http.serve_forever()
