"""Local LotSS MCP server. Only this process writes to the MCP stdout stream."""
from __future__ import annotations

import atexit
import base64
import json
from pathlib import Path
from queue import Empty, Queue
import subprocess
import tempfile
import threading
from typing import Literal

from mcp.server.fastmcp import FastMCP, Image

HERE = Path(__file__).resolve().parent
DEV = HERE.parents[1] / "generated" / "automation"
EXE = HERE / "bin" / "Release" / "net8.0-windows" / "LotssMcp.exe"
PACK = DEV / "content" / "game.pcdata"
mcp = FastMCP("LotSS development", log_level="WARNING")
lock = threading.RLock()
Target = Literal["studio", "game"]
Key = Literal["Up", "Down", "Left", "Right", "H", "G", "Y", "T", "Q", "E", "J", "K",
              "D", "Space", "Enter", "Escape", "F1", "F5", "F6", "F7", "F8", "F9", "F10"]
Tab = Literal["Maps", "Characters", "Attacks", "Cutscenes", "Dialogue", "Stats"]


class Worker:
    def __init__(self, mode: Target, project: str):
        if not EXE.is_file() or not PACK.is_file():
            raise RuntimeError("Run tools/LotssMcp/setup.ps1 first.")
        self.replies: Queue[bytes | None] = Queue()
        self.log = workspace / (mode + ".log")
        with self.log.open("ab") as errors:
            self.proc = subprocess.Popen(
                [str(EXE), mode, str(PACK), project], cwd=workspace,
                creationflags=subprocess.CREATE_NO_WINDOW, stderr=errors,
                stdin=subprocess.PIPE, stdout=subprocess.PIPE,
            )
        threading.Thread(target=self._read, daemon=True).start()

    def _read(self):
        try:
            for line in self.proc.stdout:
                if line.startswith(b"@lotss:"):
                    self.replies.put(line[7:])
        finally:
            self.replies.put(None)

    def call(self, cmd: str, **kwargs):
        if self.proc.poll() is not None:
            raise RuntimeError(f"Worker closed. Check {self.log}")
        self.proc.stdin.write(json.dumps(dict(cmd=cmd, **kwargs)).encode() + b"\n")
        self.proc.stdin.flush()
        try:
            line = self.replies.get(timeout=45)
        except Empty:
            self.close()
            raise TimeoutError(f"Worker timed out. Check {self.log}") from None
        if not line:
            raise RuntimeError(f"Worker exited. Check {self.log}")
        response = json.loads(line)
        if "error" in response:
            raise ValueError(response["error"])
        return response

    def close(self):
        if self.proc.poll() is None:
            self.proc.stdin.close()
            try:
                self.proc.wait(timeout=3)
            except subprocess.TimeoutExpired:
                self.proc.kill()
                self.proc.wait()


workers: dict[str, Worker] = {}
workspace: Path | None = None


def current(target: Target) -> Worker:
    if target not in workers:
        raise RuntimeError(f"Start {target} first.")
    return workers[target]


def launch(target: Target, project: str = ""):
    global workspace
    if workspace is None:
        DEV.mkdir(parents=True, exist_ok=True)
        workspace = Path(tempfile.mkdtemp(prefix="session-", dir=DEV))
        (workspace / ".lotss-session").touch()
    if project and (Path(project).name != project or project in (".", "..") or
                    not (workspace / "mods" / project).is_dir()):
        raise ValueError("Choose a project created in this session.")
    if target in workers:
        workers.pop(target).close()
    worker = workers[target] = Worker(target, project)
    result = worker.call("state") if target == "studio" else worker.call("step", keys=[], frames=1)
    return dict(result, session=workspace.name)


@mcp.tool()
def studio_start() -> dict:
    """Open the real editor in an isolated session. Reuses the open window. No existing player projects are opened."""
    with lock:
        return current("studio").call("state") if "studio" in workers else launch("studio")


@mcp.tool()
def studio_controls() -> dict:
    """Inspect active form controls, IDs, labels, enabled state, options (first 128), and supported buttons."""
    with lock:
        return current("studio").call("controls")


@mcp.tool()
def studio_control(control_id: int, value: str = "") -> dict:
    """Click a supported button or set a field. Use zero-based indices for lists, true/false for checkboxes, row,column,value for grid cells. Inspect again after changes."""
    with lock:
        return current("studio").call("control", id=control_id, value=value)


@mcp.tool()
def studio_open(tab: Tab, target: str = "") -> dict:
    """Open an editor. Optional map targets include first-map, @entrance for events or #npc-map-0-48 for campaign NPCs."""
    with lock:
        return current("studio").call("open", tab=tab, target=target)


@mcp.tool()
def studio_tile(column: int, row: int, palette: int = -1) -> dict:
    """Use -1 to sample, -2 to click with the current tool (including Add event), or a zero-based palette index to paint. Coordinates start at 0,0."""
    with lock:
        return current("studio").call("map", column=column, row=row, palette=palette)


@mcp.tool()
def studio_action(action: Literal["check", "save", "undo", "redo", "playtest", "export"]) -> dict:
    """Validate, persist or undo edits. Export creates a session ZIP and verifies it by reinstalling. Playtest runs Studio's F5 save and validation then replaces the sandbox game with this project."""
    with lock:
        view = current("studio").call("action", action=action)
        if action == "playtest":
            if not view.get("playtest"):
                raise RuntimeError("Studio could not launch this project.")
            view["game"] = launch("game", view["playtest"])
        return view


@mcp.tool()
def studio_trial(step: int = 0, battle: bool = False, level: int = 5, flags: list[str] | None = None) -> dict:
    """Save and replace the game with an assisted trial of the selected Maps field event. Use its zero-based step, optional battle, Goku and Piccolo level and project flags."""
    with lock:
        result = current("studio").call("trial", step=step, battle=battle, level=level, flags=flags or [])
        launch("game", result["project"])
        game = current("game")
        game.call("trial", trial=result["trial"])
        return game.call("step", keys=[], frames=1)


@mcp.tool()
def studio_resize(width: int, height: int) -> dict:
    """Change editor client area for layout checks. Width 1014-2560, height 640-1440."""
    with lock:
        return current("studio").call("resize", width=width, height=height)


@mcp.tool()
def game_start() -> dict:
    """Start or restart an unmodded sandbox game at the title screen. For project playtests use studio_action instead."""
    with lock:
        return launch("game")


@mcp.tool()
def game_step(keys: list[Key], frames: int = 1) -> dict:
    """Press keys on the first frame and hold for 1-600 frames. Empty list waits. H confirms, G backs out. Time stops between calls. Timings exclude PNG encoding and frame limiting."""
    with lock:
        return current("game").call("step", keys=keys, frames=frames)


@mcp.tool()
def inspect_state(target: Target) -> dict:
    """Read Studio or the current game including party, enemies, cards, dialogue, story flags, saves, errors and update/draw timings."""
    with lock:
        return current(target).call("state")


@mcp.tool()
def capture(target: Target) -> Image:
    """Return a PNG of the current Studio form or the last rendered game frame. Never captures other applications."""
    with lock:
        return Image(data=base64.b64decode(current(target).call("capture")["png"]), format="png")


@mcp.tool()
def stop(target: Target) -> dict:
    """Close the selected disposable process, discarding unsaved changes. Saved projects remain in this session."""
    with lock:
        if worker := workers.pop(target, None):
            worker.close()
        return {"stopped": target}


@atexit.register
def cleanup():
    for worker in workers.values():
        worker.close()


if __name__ == "__main__":
    mcp.run(transport="stdio")
