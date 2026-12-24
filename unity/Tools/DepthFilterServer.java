package com.bombayblues.bridge;

import java.io.DataInputStream;
import java.io.DataOutputStream;
import java.nio.ByteBuffer;
import java.nio.ByteOrder;

/** Runs the phone's own DepthFilter on the PC for the moving-edge test (ImmersiveEdges.cs).
 *  In: reset byte, 256x256 RGBA as Unity reads it, 256x256 little-endian depth floats top row first. Out: the map. */
public class DepthFilterServer {
    public static void main(String[] args) throws Exception {
        int n = DepthFilter.N;
        DepthFilter filter = new DepthFilter();
        DataInputStream in = new DataInputStream(new java.io.BufferedInputStream(System.in, 1 << 20));
        DataOutputStream out = new DataOutputStream(new java.io.BufferedOutputStream(System.out, 1 << 20));
        byte[] picture = new byte[n*4], depth = new byte[n*4], map = new byte[n*4];
        ByteBuffer rgb = ByteBuffer.allocate(n*12).order(ByteOrder.LITTLE_ENDIAN);
        for (int reset; (reset = in.read()) >= 0;) {
            in.readFully(picture);
            in.readFully(depth);
            filter.prepare(ByteBuffer.wrap(picture).order(ByteOrder.LITTLE_ENDIAN), rgb);
            filter.finish(ByteBuffer.wrap(depth).order(ByteOrder.LITTLE_ENDIAN),
                ByteBuffer.wrap(map).order(ByteOrder.LITTLE_ENDIAN), reset != 0);
            out.write(map);
            out.flush();
        }
    }
}
