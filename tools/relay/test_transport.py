"""Compile the real C# transport and run two peers against an ephemeral loopback relay."""
import asyncio
from pathlib import Path
from tempfile import TemporaryDirectory
from websockets.asyncio.server import serve
from server import handle

here = Path(__file__).resolve().parent
mono = Path("C:/Program Files/Unity/Hub/Editor/6000.6.8f1/Editor/Data/MonoBleedingEdge")
transport = here.parents[1] / "unity/Assets/BombayBlues/Scripts/Experiences/RoomTransport.cs"


async def run(*args):
    process = await asyncio.create_subprocess_exec(mono / "bin/mono.exe", *args)
    if await process.wait():
        raise RuntimeError("Transport check failed")


async def main():
    with TemporaryDirectory() as tmp:
        exe = Path(tmp) / "check.exe"
        await run(mono / "lib/mono/4.5/csc.exe", "-nologo", "-out:" + str(exe),
                  transport, here / "TransportTest.cs")
        async with serve(handle, "127.0.0.1", 0, max_size=642, compression=None) as server:
            await run(exe, "ws://127.0.0.1:" + str(server.sockets[0].getsockname()[1]))


if __name__ == "__main__":
    asyncio.run(main())
