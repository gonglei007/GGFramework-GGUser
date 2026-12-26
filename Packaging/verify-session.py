"""Exercise an unchanged pre-split consumer on Unity Mono and reject mismatched packages."""
import argparse
import hashlib
import json
from pathlib import Path
import shutil
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parents[1]
PACKAGES = ROOT / "GGUser/Packages"
CHANNELS = "com.gonglei.ggframework.gguser.channels"
SESSION = "com.gonglei.ggframework.gguser.session"
OLD = "channels-v0.1.0-preview.1"


def check_pair(channels, session):
    wanted = channels["dependencies"].get(SESSION)
    if channels["name"] != CHANNELS:
        raise ValueError("Expected GGUser Channels")
    if wanted is None:
        if session is not None:
            raise ValueError("Legacy Channels already contains Hosting. Remove Session or upgrade Channels.")
    elif session is None or session["name"] != SESSION or wanted != session["version"]:
        raise ValueError(f"Channels {channels['version']} requires Session {wanted}.")


def run(editor, assemblies):
    def git(*args):
        return subprocess.check_output(["git", "-C", ROOT, *args])

    legacy = json.loads(git("show", f"{OLD}:GGUser/Packages/{CHANNELS}/package.json"))
    current, hosted = [json.loads((PACKAGES / key / "package.json").read_text(encoding="utf-8-sig"))
                       for key in (CHANNELS, SESSION)]
    check_pair(legacy, None)
    check_pair(current, hosted)
    for pair in [(legacy, hosted), (current, None), (current, dict(hosted, version="0.0.0"))]:
        try:
            check_pair(*pair)
        except ValueError:
            continue
        raise RuntimeError("Invalid mixed installation was accepted")

    mono = editor.parent / "Data/MonoBleedingEdge"
    lib = mono / "lib/mono/4.5"
    sdk = subprocess.check_output(["dotnet", "--list-sdks"], text=True).strip().splitlines()[-1]
    version, folder = sdk.split(" [")
    csc = Path(folder.rstrip("]")) / version / "Roslyn/bincore/csc.dll"
    core = "GGFramework.Core.Runtime.dll"
    channels = "GGFramework.GGUser.Channels.dll"
    hosting = "GGFramework.GGUser.Hosting.dll"
    with tempfile.TemporaryDirectory() as path:
        temp = Path(path)
        def compile_to(name, sources, refs, target="library"):
            subprocess.run(["dotnet", csc, "-nologo", "-noconfig", "-nostdlib", "-deterministic",
                            "-target:" + target, "-out:" + str(temp / name),
                            *["-r:" + str(lib / x) for x in
                              ("mscorlib.dll", "System.dll", "System.Core.dll", "Facades/netstandard.dll")],
                            *["-r:" + str(x) for x in refs], *sources], check=True)

        files = []
        for f in git("ls-tree", "-r", "--name-only", OLD, f"GGUser/Packages/{CHANNELS}/Runtime").decode().splitlines():
            if f.endswith(".cs"):
                src = temp / Path(f).name
                src.write_bytes(git("show", f"{OLD}:{f}"))
                files.append(src)
        shutil.copyfile(assemblies / core, temp / core)
        compile_to(channels, files, [temp / core])
        old = (temp / channels).read_bytes()
        fixture = ROOT / "Packaging/SessionConsumer.cs"
        compile_to("Consumer.dll", [fixture], [temp / channels, temp / core])
        runner = temp / "Runner.cs"
        runner.write_text("class Runner { static void Main(string[] args) { SessionConsumer.Verify(args[0]); } }")
        compile_to("Run.exe", [runner], [temp / "Consumer.dll"], "exe")
        digest = lambda p: hashlib.sha256(p.read_bytes()).hexdigest()
        binary = digest(temp / "Consumer.dll")
        phases = []
        for stage in ("baseline", "upgrade", "rollback", "reupgrade"):
            split = stage in ("upgrade", "reupgrade")
            if split:
                for name in (channels, hosting):
                    shutil.copyfile(assemblies / name, temp / name)
            else:
                (temp / hosting).unlink(missing_ok=True)
                (temp / channels).write_bytes(old)
            if digest(temp / "Consumer.dll") != binary:
                raise RuntimeError("Consumer changed")
            owner = (hosting if split else channels)[:-4]
            subprocess.run([mono / "bin/mono.exe", temp / "Run.exe", owner], check=True)
            phases.append(dict(stage=stage, owner=owner, channels=digest(temp / channels),
                               hosting=digest(temp / hosting) if split else None))
        compile_to("Migrated.exe", [fixture, runner],
                   [temp / channels, temp / hosting, temp / core], "exe")
        subprocess.run([mono / "bin/mono.exe", temp / "Migrated.exe", hosting[:-4]], check=True)
        print(json.dumps(dict(legacy=git("rev-parse", OLD + "^{commit}").decode().strip(),
                              consumer=binary, phases=phases, migrated=True, rejectedPairs=3), indent=2))


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--check-only", action="store_true")
    parser.add_argument("editor", type=Path, nargs="?")
    parser.add_argument("assemblies", type=Path, nargs="?")
    args = parser.parse_args()
    def manifest(key):
        p = PACKAGES / key / "package.json"
        return json.loads(p.read_text(encoding="utf-8-sig")) if p.exists() else None

    check_pair(manifest(CHANNELS), manifest(SESSION))
    if not args.check_only:
        if not args.editor or not args.assemblies:
            parser.error("provide both editor and assemblies or use --check-only")
        run(args.editor, args.assemblies)
