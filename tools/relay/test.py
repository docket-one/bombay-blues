import asyncio,struct
from contextlib import AsyncExitStack
from websockets.asyncio.client import connect
from websockets.asyncio.server import serve
from websockets.exceptions import ConnectionClosed
from server import handle
async def test():
    async with serve(handle,'127.0.0.1',0,max_size=642) as s, AsyncExitStack() as stack:
        async def join(room='a'):
            return await stack.enter_async_context(connect('ws://127.0.0.1:%s/'%s.sockets[0].getsockname()[1]+room))
        a,b,c=await join(),await join(),await join('b')
        assert [await x.recv() for x in (a,b,c)]==[bytes([32,1]),bytes([32,2]),bytes([32,1])]
        data=struct.pack('<BBH5f',33,99,1,3700,2,3,359,1)
        await a.send(data)
        assert await b.recv()==bytes([33,1])+data[2:]
        try: await asyncio.wait_for(c.recv(),.1)
        except TimeoutError: pass
        else: raise AssertionError('room leak')
        await a.send(bytes([35,88])+bytes(640))
        assert await b.recv()==bytes([35,1])+bytes(640)
        print('PASS voice packet forwarding')
        await a.close()
        assert await b.recv()==bytes([34,1])
        for _ in range(7): assert (await (await join()).recv())[0]==32
        async def rejected(x):
            try: await x.recv()
            except ConnectionClosed as e: assert e.rcvd.code==1008
            else: raise AssertionError('expected rejection')
        await rejected(await join())
        await c.send(b'bad')
        await rejected(c)
        d=await join('d')
        await d.recv()
        await d.send(struct.pack('<BBH5f',33,1,0,float('nan'),0,0,0,0))
        await rejected(d)
        x,y=await join("watch_end"),await join("watch_end")
        await x.recv();await y.recv();await x.close();await y.wait_closed();assert y.close_code==1000
        host,guest=await join("watch_test"),await join("watch_test")
        await host.recv()
        await guest.recv()
        sync=struct.pack("<BBBd",36,0,1,35.5)
        await guest.send(sync)
        try:
            await asyncio.wait_for(host.recv(), .15)
        except TimeoutError:
            pass
        else:
            raise AssertionError('guest controlled playback')
        await host.send(sync)
        assert await guest.recv()==bytes([36,1])+sync[2:]
        await guest.close()
        assert await host.recv()==bytes([34,2])
        invalid = await join("watch_invalid")
        await invalid.recv()
        await invalid.send(struct.pack("<BBBd",36,0,1,float("nan")))
        await rejected(invalid)
        print("PASS watch host sync and guest control rejection")
        print('PASS assignment, spoof correction, 3700m, isolation, leave, capacity, malformed packet, NaN')
asyncio.run(asyncio.wait_for(test(),5))
