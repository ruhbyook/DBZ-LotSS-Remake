"""Exercise the actual MCP transport, Studio dialogs, rendered playtest and save slots."""
import asyncio
import base64
import json
from pathlib import Path
import struct
import sys
from mcp import ClientSession, StdioServerParameters
from mcp.client.stdio import stdio_client

HERE = Path(__file__).resolve().parent
DEV = HERE.parents[1] / "generated" / "automation"


async def verify(client):
    await client.initialize()
    tools = await client.list_tools()
    print("MCP connected", len(tools.tools))
    assert len(tools.tools) == 13

    async def call(tool, **params):
        result = await client.call_tool(tool, params)
        if result.isError:
            raise RuntimeError(f"{tool}: {result.content[0].text}")
        if tool == "capture":
            image = base64.b64decode(result.content[0].data)
            assert image.startswith(b"\x89PNG") and len(image) > 4000
            print(params["target"], struct.unpack(">II", image[16:24]), len(image))
            (folder / (params["target"] + ".png")).write_bytes(image)
            return
        return result.structuredContent or json.loads(result.content[0].text)

    async def use(label, value=""):
        controls = (await call("studio_controls"))["controls"]
        choices = [c for c in controls if c["label"] == label or c["text"] == label]
        assert len(choices) == 1, (label, [(c["id"], c["label"], c["text"]) for c in controls])
        return await call("studio_control", control_id=choices[0]["id"], value=value)

    async def step(key="", frames=5):
        state = await call("game_step", keys=[key] if key else [], frames=frames)
        assert not state["frameError"], state
        print(key, frames, *(state[x] for x in ("title", "phase", "location", "x", "y", "dialogue", "choice", "slots")))
        return state

    view = await call("studio_start")
    print(view)
    folder = DEV / view["session"]
    await use("Start with", "1")
    await use("Project name", "Cove test")
    await use("Project ID", "cove-test")
    view = await use("Create project")
    assert view["project"] == "cove-test"
    await call("studio_resize", width=1014, height=640)
    bad = await client.call_tool("studio_tile", {"column": -1, "row": 5})
    assert bad.isError and not (await call("inspect_state", target="studio"))["dirty"]
    await call("studio_open", tab="Maps", target="first-map")
    before = await call("studio_tile", column=2, row=2)
    palette = next(i for i, t in enumerate(before["map"]["sampleTiles"]) if t != before["map"]["brush"])
    painted = await call("studio_tile", column=2, row=2, palette=palette)
    assert painted["dirty"]
    assert not (await call("studio_action", action="undo"))["dirty"]
    assert (await call("studio_action", action="redo"))["dirty"]
    await call("studio_action", action="undo")
    print("Map and history passed")
    await call("studio_open", tab="Maps", target="@entrance")
    assert (await use("Edit step"))["dialog"]
    await use("Dialogue pages", "Investigate the signal?")
    await call("capture", target="studio")
    applied = await use("Apply step")
    assert applied["dirty"] and not applied["dialog"], applied
    view = await call("studio_action", action="check")
    assert view["dirty"], view
    view = await call("studio_action", action="playtest")
    assert (await call("inspect_state", target="game"))["frames"] == 1
    assert not view["dirty"] and view["game"]["project"] == "cove-test"
    exported = await call("studio_action", action="export")
    assert "Exported and verified" in exported["status"] and (folder / "cove-test.zip").is_file()
    await call("capture", target="game")
    for i in range(10):
        state = await step("H", 6)
        await step("", 18)
        if not state["title"]:
            break
    assert not state["title"]
    await step("Down", 10)
    await step("", 8)
    state = await step("H")
    assert state["dialogue"] == "Investigate the signal?", state
    await step("", 30)
    await call("capture", target="game")
    for i in range(8):
        await step("", 15)
        state = await step("H")
        if state["location"] == "first-map":
            break
    assert state["location"] == "first-map" and (state["x"], state["y"]) == (152, 136)
    await step("", 24)
    await step("F5")
    await step("H")
    await step("", 10)
    assert (await step("F9"))["slots"]["occupied"][0]
    await call("studio_action", action="playtest")
    assert (await step("F9"))["slots"]["occupied"][0]
    restored = await step("H")
    assert restored["location"] == "first-map" and not restored["title"]
    print("Saved project restored after full restart")
    await call("stop", target="studio")
    await call("studio_start")
    await use("Start with", "2")
    await use("Project name", "Scout test")
    await use("Project ID", "scout-test")
    await use("Create project")
    for tab in ("Characters", "Attacks", "Cutscenes", "Stats", "Dialogue", "Maps"):
        assert (await call("studio_open", tab=tab))["editor"] == tab
    await call("studio_open", tab="Maps", target="@the-pod")
    result = await call("studio_trial", battle=True, level=5, flags=["test"])
    assert result["testAssisted"] and result["enemies"] and "mod-flag:test" in result["flags"], result
    print("Battle", result["enemies"])
    assert result["enemies"][0]["name"] == "Scout"
    await step("", 30)
    await step("H")
    await step("", 15)
    await step("Down", 2)
    await step("H")
    advanced = await step("", 120)
    assert advanced["timing"]["samples"] == 120
    (folder / "game.png").rename(folder / "dialogue.png")
    await call("capture", target="game")
    bad = await client.call_tool("game_step", {"keys": [], "frames": 601})
    assert bad.isError
    assert (await call("inspect_state", target="game"))["project"] == "scout-test"
    for _ in range(3):
        original = await call("game_start")
        assert original["project"] is None and original["title"] and not original["frameError"]
    await call("stop", target="game")
    await call("stop", target="studio")
    print("PASS")


async def main():
    server = StdioServerParameters(command=sys.executable, args=[str(HERE / "server.py")])
    async with stdio_client(server) as (read, write):
        async with ClientSession(read, write) as client:
            await verify(client)


if __name__ == "__main__":
    asyncio.run(main())
