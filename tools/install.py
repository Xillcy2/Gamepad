"""Installs Gamepad into Kenshi\\mods\\Gamepad, and optionally enables it and writes the shareable zip.

Copies dist/Gamepad/ (what the Release build puts there: Gamepad.dll, SDL3-CS.dll, meitou.json, Gamepad.mod, README.txt, the prompt atlas,
the example layout and SDL3's library for each system under natives/), and removes the files older versions shipped that this one does not
(the Classic and Modern builds and the shim Meitou.Modding.dll). The player's own Gamepad.layout.json and recordings in the mod folder are left
alone. Refuses while the game runs (it holds Gamepad.dll open).

    python3 tools/install.py                  # into the Kenshi folder the Meitou launcher uses (launcher.json), from WSL or Windows
    python3 tools/install.py --kenshi PATH    # another Kenshi folder
    python3 tools/install.py --enable         # also add it to mods.cfg (last line), with a backup; refuses while the launcher runs
    python3 tools/install.py --zip PATH.zip   # also write the shareable zip (a Gamepad folder with the same files)
Build first: dotnet build -c Release with the .NET 11 SDK (Gamepad.csproj; it fills dist/Gamepad/).
"""
import argparse, json, os, pathlib, shutil, subprocess, sys, zipfile

ROOT = pathlib.Path(__file__).resolve().parent.parent
NAME = "Gamepad"
DIST = ROOT / "dist" / NAME                             # the Release build's mod folder
SHIPPED = ["Gamepad.dll", "SDL3-CS.dll", "meitou.json", "Gamepad.mod", "README.txt", "Gamepad_Prompts.png", "Gamepad.layout.example.json"]
NATIVES = ["win-x64", "win-arm64", "linux-x64", "linux-arm64", "osx-x64", "osx-arm64"]
# Shipped by versions before 2.2.0 (one build per game layout, and the shim), never by this one.
STALE = ["Gamepad.Classic.dll", "Gamepad.Modern.dll", "Meitou.Modding.dll"]


def windows_path(path: str) -> pathlib.Path:
    if os.name == "nt" or len(path) < 2 or path[1] != ":":
        return pathlib.Path(path)
    return pathlib.Path("/mnt") / path[0].lower() / path[3:].replace("\\", "/")


def launcher_folder():
    candidates = []
    if os.environ.get("LOCALAPPDATA"):
        candidates.append(pathlib.Path(os.environ["LOCALAPPDATA"]) / "Meitou")
    if pathlib.Path("/mnt/c/Users").exists():
        candidates += sorted(pathlib.Path("/mnt/c/Users").glob("*/AppData/Local/Meitou"))
    return next((c for c in candidates if (c / "launcher.json").exists()), None)


def kenshi_folder(arg):
    if arg:
        return windows_path(arg)
    folder = launcher_folder()
    if folder is None:
        sys.exit("Meitou's launcher.json not found: pass --kenshi")
    path = json.loads((folder / "launcher.json").read_text(encoding="utf-8-sig")).get("KenshiPath")
    if not path:
        sys.exit("launcher.json has no KenshiPath: pass --kenshi")
    return windows_path(path)


def running(name):
    tasklist = "tasklist" if os.name == "nt" else "/mnt/c/Windows/System32/tasklist.exe"
    try:
        out = subprocess.run([tasklist], capture_output=True, text=True, check=True).stdout.lower()
    except (OSError, subprocess.CalledProcessError):
        return False
    return name in out


def files():
    """(source, name in the mod folder) for everything shipped: the build's dist/Gamepad/."""
    out = [(DIST / f, f) for f in SHIPPED]
    for rid in NATIVES:
        native = DIST / "natives" / rid
        for lib in sorted(native.glob("*SDL3*")) if native.exists() else []:
            out.append((lib, f"natives/{rid}/{lib.name}"))
    return out


def enable(kenshi):
    if running("meitou-launcher.exe"):
        sys.exit("the Meitou launcher is open: close it first (on Play it rewrites mods.cfg and would drop the new line), then run --enable again")
    cfg = kenshi / "data" / "mods.cfg"
    lines = cfg.read_text(encoding="utf-8").splitlines() if cfg.exists() else []
    if f"{NAME}.mod" not in [l.strip() for l in lines]:
        shutil.copy2(cfg, cfg.with_name(f"mods.cfg.before-{NAME.lower()}")) if cfg.exists() else None
        with open(cfg, "a", newline="") as f:
            if lines and not cfg.read_bytes().endswith(b"\n"):
                f.write("\r\n")
            f.write(f"{NAME}.mod\r\n")
        print(f"added {NAME}.mod as the last line of {cfg}")
    else:
        print(f"{NAME}.mod is already in mods.cfg")


def main():
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--kenshi")
    ap.add_argument("--zip")
    ap.add_argument("--enable", action="store_true")
    args = ap.parse_args()
    shipped = files()
    missing = [str(src) for src, _ in shipped if not src.exists()]
    if missing:
        sys.exit("missing (build first: dotnet build -c Release):\n  " + "\n  ".join(missing))
    if not any(name.startswith("natives/") for _, name in shipped):
        sys.exit("no SDL3 natives in dist/Gamepad/natives: build with dotnet build -c Release (Gamepad.csproj copies them)")
    if running("meitouclient.exe"):
        sys.exit("the game is running: close it first (it holds Gamepad.dll open)")
    kenshi = kenshi_folder(args.kenshi)
    target = kenshi / "mods" / NAME
    target.mkdir(parents=True, exist_ok=True)
    for old in STALE:
        if (target / old).exists():
            (target / old).unlink()
            print(f"removed {old} (an older version's file)")
    for src, name in shipped:
        (target / name).parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(src, target / name)
    print(f"installed into {target} ({len(shipped)} files)")
    if args.enable:
        enable(kenshi)
    if args.zip:
        zip_path = windows_path(args.zip)
        with zipfile.ZipFile(zip_path, "w", zipfile.ZIP_DEFLATED) as z:
            for src, name in shipped:
                z.write(src, f"{NAME}/{name}")
        print(f"wrote {zip_path}")


if __name__ == "__main__":
    main()
