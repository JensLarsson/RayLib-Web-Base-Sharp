#!/usr/bin/env python3
"""Serve a Raylib-cs web build locally.

Usage:  python serve-web.py [port] [where]
port:   default 8080
where:  the AppBundle folder, or a folder to look for one in (a game's project folder, say).
        Default: this script's folder, which works while the repository holds one web build.
Build first, in the game's folder:  dotnet publish -r browser-wasm -c Release

A plain static server is enough, but it must send JavaScript/WebAssembly MIME types that browsers
accept for ES modules (Python's default on Windows can return text/plain for .js). Caching is
disabled so a fresh `dotnet publish` shows up on reload.
"""
import glob
import os
import sys
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer

HERE = os.path.dirname(os.path.abspath(__file__))


class Handler(SimpleHTTPRequestHandler):
    extensions_map = {
        **SimpleHTTPRequestHandler.extensions_map,
        ".js": "text/javascript",
        ".mjs": "text/javascript",
        ".wasm": "application/wasm",
        ".json": "application/json",
        ".map": "application/json",
        ".html": "text/html; charset=utf-8",
        ".css": "text/css",
        ".ico": "image/x-icon",
        ".dat": "application/octet-stream",
        ".blat": "application/octet-stream",
        ".pdb": "application/octet-stream",
        ".dll": "application/octet-stream",
        ".webcil": "application/octet-stream",
        "": "application/octet-stream",
    }

    def end_headers(self):
        self.send_header("Cache-Control", "no-store")
        super().end_headers()

    def log_message(self, fmt, *args):
        sys.stdout.write("%s - %s\n" % (self.address_string(), fmt % args))
        sys.stdout.flush()


def find_bundle(where):
    """The web build at `where`, or the only one somewhere under it."""
    if os.path.isfile(os.path.join(where, "index.html")):
        return where
    pattern = os.path.join(where, "**", "bin", "Release", "*", "browser-wasm", "AppBundle")
    found = [p for p in glob.glob(pattern, recursive=True) if os.path.isfile(os.path.join(p, "index.html"))]
    if len(found) == 1:
        return found[0]
    if not found:
        sys.exit(f"No web build under {where}\nBuild it first, in the game's folder:  dotnet publish -r browser-wasm -c Release")
    sys.exit("Several web builds; pass the one to serve:\n  " + "\n  ".join(sorted(found)))


def main():
    port = int(sys.argv[1]) if len(sys.argv) > 1 else 8080
    root = find_bundle(os.path.abspath(sys.argv[2]) if len(sys.argv) > 2 else HERE)

    def handler(*args, **kwargs):
        return Handler(*args, directory=root, **kwargs)

    with ThreadingHTTPServer(("127.0.0.1", port), handler) as httpd:
        print(f"Serving {root}", flush=True)
        print(f"  -> http://localhost:{port}/   (Ctrl+C to stop)", flush=True)
        try:
            httpd.serve_forever()
        except KeyboardInterrupt:
            pass


if __name__ == "__main__":
    main()
