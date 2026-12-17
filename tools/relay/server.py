"""Private LAN playtest only. Protocol v2: 24 bytes, <type,id,tick,x,y,z,yaw,pitch>."""
import asyncio, re, time, struct, math
from collections import defaultdict
from websockets.asyncio.server import serve
from websockets.exceptions import ConnectionClosed
rooms=defaultdict(dict)
async def handle(ws):
    key=ws.request.path
    if not re.fullmatch(r'/[A-Za-z0-9_-]{1,96}',key):
        return await ws.close(1008,'room')
    if key not in rooms and len(rooms) >= 32:
        return await ws.close(1008,'capacity')
    room=rooms[key]
    if len(room)>=8: return await ws.close(1008,'full')
    number=next(i for i in range(1,9) if i not in room)
    room[number]=ws
    watching=key.startswith("/watch_")
    def broadcast(data):
        for peer in list(room.values()):
            if peer!=ws and peer.transport.get_write_buffer_size()<65536:
                from websockets.asyncio.server import broadcast
                broadcast([peer],data)
    try:
        await ws.send(bytes([32,number]))
        start=time.monotonic()
        count=0
        async for packet in ws:
            if time.monotonic()-start>=1: start,count=time.monotonic(),0
            count+=1
            if count>90 or not isinstance(packet,bytes) or not packet:
                return await ws.close(1008,'packet')
            if not watching and packet[0]==35 and len(packet)==642:
                broadcast(bytes([35,number])+packet[2:])
                continue
            if watching:
                if packet[0]!=36 or len(packet)!=11 or packet[2]>1: return await ws.close(1008,'sync')
                seconds=struct.unpack_from('<d',packet,3)[0]
                if not 0<=seconds<=604800: return await ws.close(1008,'time')
                if number==next(iter(room)): broadcast(bytes([36,number])+packet[2:])
                continue
            if len(packet)!=24 or packet[0]!=33: return await ws.close(1008,'format')
            if not all(math.isfinite(x) and abs(x)<100000 for x in struct.unpack_from('<5f',packet,4)):
                return await ws.close(1008,'pose')
            broadcast(bytes([33,number])+packet[2:])
    except ConnectionClosed: pass
    finally:
        room.pop(number,None)
        if watching and number==1 and rooms.get(key) is room:
            rooms.pop(key,None)
            for peer in list(room.values()): await peer.close(1000,"host left")
        broadcast(bytes([34,number]))
        if not room and rooms.get(key) is room: rooms.pop(key,None)
if __name__=='__main__':
    async def run():
        async with serve(handle,'127.0.0.1',8765,max_size=642,compression=None):
            await asyncio.Future()
    asyncio.run(run())
