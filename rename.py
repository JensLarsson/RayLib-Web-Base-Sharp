#!/usr/bin/env python3
"""Gives a copy of this project its game's name:  python rename.py "Comet Catcher"

From the name it sets:
  the window title      Program.cs (also the desktop's save folder, %AppData%/<name>)
  the page title        Web/index.html
  the namespace         CometCatcher: RootNamespace in the .csproj and every namespace and using outside Engine/
  the project file      CometCatcher.csproj (the .wasm and .exe are named after it)
  the apps' names       Android/game.properties and iOS/Game.xcconfig, and their ids' last part: com.example.cometcatcher

It reads the current names from the project, so it can be run again to rename again. Engine/ is left alone.
Colours are not changed: set them in Theme.cs and Web/index.html (README.md, "Make it yours"). An app id whose last
part isn't the one made from the old name was set by hand, and is left alone too: the stores never let it change.
"""
import glob
import html
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
# Names the namespace can't take: it would clash with the engine, raylib, or a type of the game's own.
TAKEN = {"Engine", "Raylib", "Raylib_cs", "System", "Scenes"}


def read(path):
    with open(path, encoding="utf-8", newline="") as f:
        return f.read()


def write(path, text):
    with open(path, "w", encoding="utf-8", newline="") as f:
        f.write(text)


def namespace_for(name, taken):
    """'Comet Catcher' -> 'CometCatcher': each word's first letter made a capital, the rest kept as typed."""
    words = re.findall(r"[A-Za-z0-9]+", re.sub(r"['’]", "", name))   # Ken's Quest -> KensQuest
    ident = "".join(w[0].upper() + w[1:] for w in words)
    if not ident:
        sys.exit(f"'{name}' has no letters or digits to make a namespace from.")
    if ident[0].isdigit():
        ident = "Game" + ident
    if ident in taken:
        ident += "Game"
    return ident


def game_files():
    """The game's own .cs files: everything outside Engine/, bin/ and obj/."""
    for path in glob.glob(os.path.join(HERE, "**", "*.cs"), recursive=True):
        top = os.path.relpath(path, HERE).split(os.sep)[0]
        if top not in ("Engine", "bin", "obj"):
            yield path


def main():
    if len(sys.argv) != 2 or not sys.argv[1].strip():
        sys.exit(__doc__)
    name = sys.argv[1].strip()
    if re.search(r'[<>:"/\\|?*\x00-\x1f]', name) or name.endswith("."):
        sys.exit(f"'{name}' also names the desktop's save folder, so it can't hold < > : \" / \\ | ? * or end in a dot.")

    projects = glob.glob(os.path.join(HERE, "*.csproj"))
    if len(projects) != 1:
        sys.exit(f"Expected one .csproj next to rename.py, found {len(projects)}.")
    project = projects[0]
    project_text = read(project)
    old = re.search(r"<RootNamespace>\s*([\w.]+)\s*</RootNamespace>", project_text)
    if not old:
        sys.exit(f"No <RootNamespace> in {os.path.basename(project)}.")
    old_ns = old.group(1)

    files = list(game_files())
    types = set()
    for path in files:
        types |= set(re.findall(r"\b(?:class|record|struct|interface|enum)\s+(\w+)", read(path)))
    new_ns = namespace_for(name, TAKEN | types)

    # The namespace, in the project file and in the game's code.
    write(project, project_text.replace(old.group(0), f"<RootNamespace>{new_ns}</RootNamespace>"))
    word = re.compile(rf"\b{re.escape(old_ns)}\b")
    changed = 0
    for path in files:
        text = read(path)
        new_text = word.sub(new_ns, text)
        if new_text != text:
            write(path, new_text)
            changed += 1

    # The window title.
    program = os.path.join(HERE, "Program.cs")
    text = read(program)
    quoted = name.replace("\\", "\\\\").replace('"', '\\"')
    text, found = re.subn(r'(HostOptions\s+Window\s*=\s*new\()"(?:[^"\\]|\\.)*"', lambda m: f'{m.group(1)}"{quoted}"', text)
    if not found:
        sys.exit('No `HostOptions Window = new("...", ...)` in Program.cs to set the title in.')
    write(program, text)

    # The page title.
    page = os.path.join(HERE, "Web", "index.html")
    text = read(page)
    text, found = re.subn(r"<title>.*?</title>", lambda m: f"<title>{html.escape(name, quote=False)}</title>", text, count=1, flags=re.S)
    if not found:
        sys.exit("No <title> in Web/index.html to set.")
    write(page, text)

    # The apps' names and ids. An id keeps its domain; its last part follows the namespace.
    ids = []
    for path, name_key, id_key in (
        (os.path.join(HERE, "Android", "game.properties"), "name", "id"),
        (os.path.join(HERE, "iOS", "Game.xcconfig"), "GAME_NAME", "PRODUCT_BUNDLE_IDENTIFIER"),
    ):
        if not os.path.isfile(path):
            continue
        text = read(path)
        text, found = re.subn(rf"^({name_key}[ \t]*=[ \t]*)[^\r\n]*", lambda m: m.group(1) + name, text, count=1, flags=re.M)
        if not found:
            sys.exit(f"No {name_key} in {os.path.relpath(path, HERE)} to set.")

        def new_id(m):
            domain, _, last = m.group(2).rpartition(".")
            if last != old_ns.lower():
                return m.group(0)
            made = f"{domain}.{new_ns.lower()}" if domain else new_ns.lower()
            ids.append((os.path.relpath(path, HERE), m.group(2), made))
            return m.group(1) + made

        text = re.sub(rf"^({id_key}[ \t]*=[ \t]*)([^\r\n]*?)[ \t]*$", new_id, text, count=1, flags=re.M)
        write(path, text)

    # The project file's name, last, so a run that stopped above can be run again.
    new_project = os.path.join(HERE, new_ns + ".csproj")
    if os.path.normcase(new_project) != os.path.normcase(project):
        os.replace(project, new_project)

    print(f"Named the game '{name}':")
    print(f"  window and page title  {name}")
    print(f"  namespace              {old_ns} -> {new_ns} ({changed} files)")
    print(f"  project file           {os.path.basename(project)} -> {os.path.basename(new_project)}")
    for where, before, after in ids:
        print(f"  app id                 {before} -> {after} ({where})")
    if os.path.isdir(os.path.join(HERE, "obj")):
        print("Delete bin/ and obj/ before the next build: they still hold the old name's build.")


if __name__ == "__main__":
    main()
