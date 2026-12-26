package com.bombayblues.bridge;

import android.Manifest;
import android.app.Activity;
import android.content.Context;
import android.content.pm.PackageManager;
import android.graphics.ImageFormat;
import android.graphics.Rect;
import android.hardware.camera2.CameraAccessException;
import android.hardware.camera2.CameraCaptureSession;
import android.hardware.camera2.CameraCharacteristics;
import android.hardware.camera2.CameraDevice;
import android.hardware.camera2.CameraManager;
import android.hardware.camera2.CameraMetadata;
import android.hardware.camera2.CaptureResult;
import android.hardware.camera2.TotalCaptureResult;
import android.hardware.camera2.CaptureRequest;
import android.hardware.camera2.params.StreamConfigurationMap;
import android.media.Image;
import android.media.ImageReader;
import android.os.Build;
import android.os.Handler;
import android.os.HandlerThread;
import android.os.SystemClock;
import android.util.Log;
import android.util.Range;
import android.util.Size;
import android.util.SizeF;
import android.view.Surface;

import java.nio.ByteBuffer;
import java.nio.ByteOrder;
import java.util.Collections;

/**
 * The rear camera for hand tracking, through Camera2, at a steady frame rate. Unity's WebCamTexture
 * asks for a rate but lets auto-exposure stretch each frame in dim rooms (15 fps measured on the G57
 * indoors), which halved how often the hand updated. Here auto-exposure is held to a fixed range
 * (30-30 where the camera offers it), so frames come 30 times a second and dim scenes just come out
 * darker, which the hand models handle.
 *
 * <p>It uses the widest rear lens (founder, 9 Dec: hands through the 0.5x camera; design.md 6, hand
 * zone), so a hand resting low or out to the side stays in view: on the G57 that is the 1.64 mm
 * ultra-wide (about 96 by 80 degrees) rather than the main camera (69 by 54). Phones that only expose
 * one logical rear camera reach their ultra-wide through a zoom ratio below 1, which this asks for
 * instead, scaling the calibration to match. Some phones leave the ultra-wide out of the camera list
 * apps get but still open it by its id, so ids 0-7 are tried too; a camera that won't describe itself
 * to us is one we may not use. One that then fails before its first frame is skipped for the rest of
 * the session, and the hand tracker's reopen takes the next widest.
 *
 * <p>Each frame is converted from YUV to RGBA (top row first, in the sensor's orientation) on the
 * camera's own thread into one of three direct buffers. {@link #latest()} names the newest finished
 * buffer; Unity copies it out by its address. Three buffers mean the one Unity reads is never the one
 * being written, even when a frame lands mid-copy.
 */
public final class BBCamera {
    private static final String TAG = "BBCamera";
    // Cameras that failed to open or stream this session: skipped from then on.
    private static final java.util.Set<String> failed = java.util.Collections.synchronizedSet(new java.util.HashSet<>());

    private final Context context;
    private final HandlerThread thread;
    private final Handler handler;
    private CameraDevice device;
    private CameraCaptureSession session;
    private ImageReader reader;
    private final ByteBuffer[] frames = new ByteBuffer[3];
    private final long[] stamps = new long[3];
    private volatile int published = -1;
    // Skip YUV conversion when inference is searching slowly. A burst of requests
    // restores full camera cadence without closing or reconfiguring Camera2.
    private volatile long lastRequest, fullRateUntil;
    private volatile long lastConverted, deferUntil;

    public void deferConversion(int milliseconds) {
        deferUntil = SystemClock.elapsedRealtimeNanos() + Math.min(280, Math.max(0, milliseconds)) * 1000000L;
    }
    private volatile int count;
    private int width, height;
    private float fx, fy, cx, cy;
    private int rotation;
    private String description = "";
    private volatile String error;
    private long clockOffsetNs;
    private int[] fpsRange = {30, 30};
    // The zoom ratio asked for: below 1 on a logical camera that reaches its ultra-wide that way.
    private float zoom = 1f;
    // Whether the lens focuses: the G57's ultra-wide is fixed-focus (hyperfocal 1.8 m, so sharp from
    // about 0.9 m; a hand at arm's length is slightly soft, which at 640x480 matters little).
    private boolean continuousFocus;
    private volatile long convertNanos;
    // How long the shutter stays open and how old a picture is when the camera hands it over: a long
    // shutter blurs quick hands, and age is delay nothing later can win back. Logged every ten seconds.
    private volatile long exposureNanos, nextTiming;
    private volatile int sensitivity;
    // For quick hands: a shutter of 10 ms, chosen here because auto-exposure keeps it open as long as a picture
    // lasts (30 ms), which smears a hand that moves. Steps of 10 ms, or lamps on 50 Hz mains make bands.
    private static final long STEP = 10000000L;
    private CaptureRequest.Builder request;
    private CameraCaptureSession.CaptureCallback timing;
    private Range<Integer> isoRange, boostRange;
    private Range<Long> shutterRange;
    private boolean manual, quick;
    private int steps, metered;
    private double wanted, given, brightness;
    private String cameraId;

    public BBCamera(Activity activity, int wantWidth, int wantHeight, int wantFps) {
        context = activity.getApplicationContext();
        thread = new HandlerThread("BBCamera");
        thread.start();
        handler = new Handler(thread.getLooper());
        if (context.checkSelfPermission(Manifest.permission.CAMERA) != PackageManager.PERMISSION_GRANTED) {
            error = "no camera permission";
            return;
        }
        try {
            open(activity, wantWidth, wantHeight, wantFps);
        } catch (Throwable t) {
            error = t.toString();
            Log.e(TAG, "Couldn't open the camera", t);
        }
    }

    private void open(Activity activity, int wantWidth, int wantHeight, int wantFps) throws CameraAccessException {
        CameraManager manager = (CameraManager) context.getSystemService(Context.CAMERA_SERVICE);
        // The rear camera that sees the most across, counting a zoom ratio below 1 where one is offered.
        String id = null;
        CameraCharacteristics chars = null;
        double widest = 0;
        java.util.LinkedHashSet<String> ids = new java.util.LinkedHashSet<>(java.util.Arrays.asList(manager.getCameraIdList()));
        int listed = ids.size();
        for (int i = 0; i < 8; i++) ids.add(Integer.toString(i));
        int index = 0;
        for (String candidate : ids) {
            boolean unlisted = index++ >= listed;
            if (failed.contains(candidate)) continue;
            CameraCharacteristics c;
            try {
                c = manager.getCameraCharacteristics(candidate);
            } catch (IllegalArgumentException | CameraAccessException | SecurityException e) {
                continue;
            }
            Integer facing = c.get(CameraCharacteristics.LENS_FACING);
            if (facing == null || facing != CameraCharacteristics.LENS_FACING_BACK || !canStream(c)) continue;
            double across = degreesAcross(c);
            Log.i(TAG, String.format(java.util.Locale.US, "Rear camera %s%s sees %.0f degrees across", candidate,
                    unlisted ? " (not in the camera list)" : "", across));
            // Ties keep the first, the main camera.
            if (id == null || across > widest + 1.0) {
                id = candidate;
                chars = c;
                widest = across;
            }
        }
        if (id == null) throw new IllegalStateException("no rear camera");
        zoom = lowestZoom(chars);
        isoRange = chars.get(CameraCharacteristics.SENSOR_INFO_SENSITIVITY_RANGE);
        shutterRange = chars.get(CameraCharacteristics.SENSOR_INFO_EXPOSURE_TIME_RANGE);
        boostRange = chars.get(CameraCharacteristics.CONTROL_POST_RAW_SENSITIVITY_BOOST_RANGE);
        for (int capability : chars.get(CameraCharacteristics.REQUEST_AVAILABLE_CAPABILITIES))
            if (capability == CameraMetadata.REQUEST_AVAILABLE_CAPABILITIES_MANUAL_SENSOR)
                manual = isoRange != null && shutterRange != null;
        int[] focusModes = chars.get(CameraCharacteristics.CONTROL_AF_AVAILABLE_MODES);
        if (focusModes != null) {
            for (int mode : focusModes) {
                if (mode == CameraMetadata.CONTROL_AF_MODE_CONTINUOUS_VIDEO) continuousFocus = true;
            }
        }

        StreamConfigurationMap map = chars.get(CameraCharacteristics.SCALER_STREAM_CONFIGURATION_MAP);
        Size best = null;
        for (Size s : map.getOutputSizes(ImageFormat.YUV_420_888)) {
            // The wanted size, or the smallest 4:3 at least as wide.
            if (s.getWidth() * 3 != s.getHeight() * 4 || s.getWidth() < wantWidth) continue;
            if (best == null || s.getWidth() < best.getWidth()) best = s;
        }
        if (best == null) best = new Size(wantWidth, wantHeight);
        width = best.getWidth();
        height = best.getHeight();

        Range<Integer>[] ranges = chars.get(CameraCharacteristics.CONTROL_AE_AVAILABLE_TARGET_FPS_RANGES);
        Range<Integer> chosen = null;
        if (ranges != null) {
            for (Range<Integer> r : ranges) {
                if (r.getLower() == wantFps && r.getUpper() == wantFps) chosen = r;
            }
            if (chosen == null) {
                for (Range<Integer> r : ranges) {
                    if (r.getUpper() == wantFps && (chosen == null || r.getLower() > chosen.getLower())) chosen = r;
                }
            }
        }
        if (chosen != null) fpsRange = new int[] {chosen.getLower(), chosen.getUpper()};

        Rect active = chars.get(CameraCharacteristics.SENSOR_INFO_ACTIVE_ARRAY_SIZE);
        // The output is the largest centred region of the active array with its aspect, scaled.
        float cropW = active.width(), cropH = active.height();
        if (cropW / cropH > (float) width / height) cropW = cropH * width / height; else cropH = cropW * height / width;
        float scale = width / cropW;
        float left = (active.width() - cropW) / 2f, top = (active.height() - cropH) / 2f;
        float[] cal = chars.get(CameraCharacteristics.LENS_INTRINSIC_CALIBRATION);
        String intrinsicsFrom;
        if (cal != null && cal[0] > 0 && cal[1] > 0) {
            fx = cal[0] * scale; fy = cal[1] * scale;
            cx = (cal[2] - left) * scale; cy = (cal[3] - top) * scale;
            intrinsicsFrom = "calibration";
        } else {
            float[] focal = chars.get(CameraCharacteristics.LENS_INFO_AVAILABLE_FOCAL_LENGTHS);
            SizeF physical = chars.get(CameraCharacteristics.SENSOR_INFO_PHYSICAL_SIZE);
            Size pixels = chars.get(CameraCharacteristics.SENSOR_INFO_PIXEL_ARRAY_SIZE);
            float pixelsPerMm = pixels.getWidth() / physical.getWidth();
            fx = fy = shortest(focal) * pixelsPerMm * scale;
            cx = width / 2f; cy = height / 2f;
            intrinsicsFrom = "focal length";
        }
        if (zoom < 1f) {
            // Zoomed out about the image's centre: the calibration is for a ratio of 1. Close, not
            // exact, since the camera switches to its ultra-wide lens to do it.
            fx *= zoom; fy *= zoom;
            cx = width / 2f + (cx - width / 2f) * zoom;
            cy = height / 2f + (cy - height / 2f) * zoom;
            intrinsicsFrom += String.format(java.util.Locale.US, ", zoom %.2f", zoom);
        }

        Integer sensor = chars.get(CameraCharacteristics.SENSOR_ORIENTATION);
        int display;
        switch (activity.getWindowManager().getDefaultDisplay().getRotation()) {
            case Surface.ROTATION_90: display = 90; break;
            case Surface.ROTATION_180: display = 180; break;
            case Surface.ROTATION_270: display = 270; break;
            default: display = 0;
        }
        rotation = ((sensor == null ? 90 : sensor) - display + 360) % 360;

        Integer source = chars.get(CameraCharacteristics.SENSOR_INFO_TIMESTAMP_SOURCE);
        boolean realtime = source != null && source == CameraMetadata.SENSOR_INFO_TIMESTAMP_SOURCE_REALTIME;
        // Stamps on the boot-time clock, as the motion sensors' are, so a frame finds its head pose.
        clockOffsetNs = realtime ? 0 : SystemClock.elapsedRealtimeNanos() - System.nanoTime();

        for (int i = 0; i < frames.length; i++) {
            frames[i] = ByteBuffer.allocateDirect(width * height * 4).order(ByteOrder.nativeOrder());
        }
        description = String.format(java.util.Locale.US,
                "Camera2 %s (%.0f deg across) %dx%d at %d-%d fps (AE held), focal %.1f/%.1f px (%s), centre %.1f,%.1f, image turned %d deg, clock %s",
                id, widest, width, height, fpsRange[0], fpsRange[1], fx, fy, intrinsicsFrom, cx, cy, rotation, realtime ? "boot time" : "monotonic, offset");

        reader = ImageReader.newInstance(width, height, ImageFormat.YUV_420_888, 3);
        reader.setOnImageAvailableListener(this::onImage, handler);
        final String opened = id;
        try {
            manager.openCamera(id, new CameraDevice.StateCallback() {
                @Override public void onOpened(CameraDevice camera) { device = camera; startSession(); }
                @Override public void onDisconnected(CameraDevice camera) { camera.close(); device = null; fail(opened, "camera disconnected"); }
                @Override public void onError(CameraDevice camera, int code) { camera.close(); device = null; fail(opened, "camera error " + code); }
            }, handler);
        } catch (IllegalArgumentException | SecurityException e) {
            failed.add(id);
            throw e;
        }
        cameraId = id;
    }

    // A camera that fails before its first frame is one this phone won't let us use: skipped from now on.
    private void fail(String id, String why) {
        if (count == 0) {
            failed.add(id);
            Log.w(TAG, "Camera " + id + " failed before its first frame (" + why + "); the next one is tried on reopening");
        }
        error = why;
    }

    // Whether ordinary apps can stream from it: some phones list depth or monochrome sensors as cameras.
    private static boolean canStream(CameraCharacteristics c) {
        int[] capabilities = c.get(CameraCharacteristics.REQUEST_AVAILABLE_CAPABILITIES);
        if (capabilities == null) return false;
        for (int capability : capabilities) {
            if (capability == CameraMetadata.REQUEST_AVAILABLE_CAPABILITIES_BACKWARD_COMPATIBLE) return true;
        }
        return false;
    }

    // How many degrees the sensor sees across its width through its shortest lens, at its lowest zoom.
    private static double degreesAcross(CameraCharacteristics c) {
        float[] focal = c.get(CameraCharacteristics.LENS_INFO_AVAILABLE_FOCAL_LENGTHS);
        SizeF physical = c.get(CameraCharacteristics.SENSOR_INFO_PHYSICAL_SIZE);
        if (focal == null || focal.length == 0 || physical == null) return 0;
        double halfWidth = physical.getWidth() / 2.0 / lowestZoom(c);
        return Math.toDegrees(2 * Math.atan(halfWidth / shortest(focal)));
    }

    // The lowest zoom ratio the camera offers, at most 1 (Android 11 and later; 1 before).
    private static float lowestZoom(CameraCharacteristics c) {
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.R) return 1f;
        Range<Float> range = c.get(CameraCharacteristics.CONTROL_ZOOM_RATIO_RANGE);
        return range == null ? 1f : Math.min(1f, Math.max(0.1f, range.getLower()));
    }

    private static float shortest(float[] focal) {
        float min = focal[0];
        for (float f : focal) min = Math.min(min, f);
        return min;
    }

    @SuppressWarnings("deprecation")
    private void startSession() {
        try {
            request = device.createCaptureRequest(CameraDevice.TEMPLATE_RECORD);
            request.addTarget(reader.getSurface());
            request.set(CaptureRequest.CONTROL_AE_TARGET_FPS_RANGE, new Range<>(fpsRange[0], fpsRange[1]));
            if (zoom < 1f && Build.VERSION.SDK_INT >= Build.VERSION_CODES.R)
                request.set(CaptureRequest.CONTROL_ZOOM_RATIO, zoom);
            if (continuousFocus)
                request.set(CaptureRequest.CONTROL_AF_MODE, CaptureRequest.CONTROL_AF_MODE_CONTINUOUS_VIDEO);
            request.set(CaptureRequest.CONTROL_VIDEO_STABILIZATION_MODE, CaptureRequest.CONTROL_VIDEO_STABILIZATION_MODE_OFF);
            request.set(CaptureRequest.NOISE_REDUCTION_MODE, CaptureRequest.NOISE_REDUCTION_MODE_FAST);
            request.set(CaptureRequest.EDGE_MODE, CaptureRequest.EDGE_MODE_FAST);
            device.createCaptureSession(Collections.singletonList(reader.getSurface()), new CameraCaptureSession.StateCallback() {
                @Override public void onConfigured(CameraCaptureSession s) {
                    session = s;
                    try {
                        s.setRepeatingRequest(request.build(), timing = new CameraCaptureSession.CaptureCallback() {
                            @Override public void onCaptureCompleted(CameraCaptureSession on, CaptureRequest asked, TotalCaptureResult result) {
                                Long open = result.get(CaptureResult.SENSOR_EXPOSURE_TIME);
                                Integer iso = result.get(CaptureResult.SENSOR_SENSITIVITY);
                                if (open != null) exposureNanos = open;
                                if (iso != null) sensitivity = iso;
                            }
                        }, handler);
                    }
                    catch (Throwable t) { error = t.toString(); }
                }
                @Override public void onConfigureFailed(CameraCaptureSession s) { fail(cameraId, "capture session failed"); }
            }, handler);
        } catch (Throwable t) {
            error = t.toString();
            Log.e(TAG, "Couldn't start the capture", t);
        }
    }

    /** A short shutter, while hands are played with; the camera's own exposure otherwise. */
    public void setQuick(boolean on) {
        handler.post(() -> {
            if (on == quick || !manual || request == null || session == null) return;
            if (on && (exposureNanos == 0 || sensitivity == 0)) return;
            quick = on;
            if (on) {
                // From where the camera's own exposure stood, and as bright as that made it.
                wanted = given = (double) exposureNanos * sensitivity;
                brightness = 0;
                steps = 0;
                metered = 0;
            } else {
                request.set(CaptureRequest.CONTROL_AE_MODE, CaptureRequest.CONTROL_AE_MODE_ON);
                repeat();
            }
        });
    }

    private void repeat() {
        try { session.setRepeatingRequest(request.build(), timing, handler); }
        catch (Throwable t) {
            // The camera's own exposure is always there to go back to.
            Log.w(TAG, "No short shutter", t);
            manual = quick = false;
            try {
                request.set(CaptureRequest.CONTROL_AE_MODE, CaptureRequest.CONTROL_AE_MODE_ON);
                session.setRepeatingRequest(request.build(), timing, handler);
            } catch (Throwable again) { error = again.toString(); }
        }
    }

    // Our own exposure, a few times a second: how bright the picture is, against how bright the camera made it.
    private void meter() {
        if (!quick || ++metered % 8 != 0) return;
        long sum = 0;
        int n = 0;
        for (int i = 0; i < width * height && i < yBytes.length; i += 97, n++) sum += yBytes[i] & 0xff;
        double mean = Math.max(1.0, (double) sum / Math.max(1, n) - 16.0);
        if (brightness == 0) brightness = Math.min(120, Math.max(60, mean));
        wanted = given * Math.min(2.5, Math.max(0.4, Math.pow(brightness / mean, 1.6)));
        int most = isoRange.getUpper();
        double boost = boostRange == null ? 1 : Math.min(2.0, boostRange.getUpper() / 100.0);
        // A little dark is better than blurred: the hand models see a dark hand, but not a smeared one.
        int needed = 1;
        while (needed < 3 && needed * STEP * most * boost < wanted * (needed < steps ? 0.7 : 0.5)) needed++;
        long shutter = needed * STEP;
        double iso = wanted / shutter;
        if (iso < isoRange.getLower()) {
            shutter = Math.max(shutterRange.getLower(), (long) (wanted / isoRange.getLower()));
            iso = isoRange.getLower();
        }
        double extra = Math.min(boost, Math.max(1.0, iso / most));
        iso = Math.min(iso, most);
        double now = shutter * iso * extra;
        if (steps == needed && Math.abs(now / given - 1) < 0.12) return;
        steps = needed;
        given = now;
        request.set(CaptureRequest.CONTROL_AE_MODE, CaptureRequest.CONTROL_AE_MODE_OFF);
        request.set(CaptureRequest.SENSOR_EXPOSURE_TIME, shutter);
        request.set(CaptureRequest.SENSOR_FRAME_DURATION, 33333333L);
        request.set(CaptureRequest.SENSOR_SENSITIVITY, (int) iso);
        if (boostRange != null) request.set(CaptureRequest.CONTROL_POST_RAW_SENSITIVITY_BOOST, (int) (extra * 100));
        repeat();
    }

    private void onImage(ImageReader r) {
        Image image;
        try { image = r.acquireLatestImage(); }
        catch (IllegalStateException closed) { return; }
        if (image == null) return;
        try {
            long start = SystemClock.elapsedRealtimeNanos();
            if (start < deferUntil) return; // finally still closes the acquired image
            if (published >= 0 && start > fullRateUntil &&
                (start - lastConverted < 55000000L || start - lastRequest > 400000000L)) return;
            int target = (published + 1 + 3) % 3;
            convert(image, frames[target]);
            stamps[target] = image.getTimestamp() + clockOffsetNs;
            published = target;
            lastConverted = start;
            count++;
            meter();
            convertNanos = SystemClock.elapsedRealtimeNanos() - start;
            if (start > nextTiming) {
                nextTiming = start + 10000000000L;
                Log.i(TAG, String.format(java.util.Locale.US, "Pictures: shutter %.1f ms, ISO %d%s, %d ms old when handed over, converted in %.1f ms",
                        exposureNanos / 1e6, sensitivity, quick ? " (ours)" : "", (start - stamps[target]) / 1000000L, convertNanos / 1e6));
            }
        } finally {
            image.close();
        }
    }

    // BT.601 limited range, the camera's YUV, to RGBA bytes.
    private void convert(Image image, ByteBuffer out) {
        Image.Plane[] planes = image.getPlanes();
        ByteBuffer y = planes[0].getBuffer(), u = planes[1].getBuffer(), v = planes[2].getBuffer();
        int yRow = planes[0].getRowStride(), yPix = planes[0].getPixelStride();
        int uvRow = planes[1].getRowStride(), uvPix = planes[1].getPixelStride();
        // Bulk copies first: reading a direct buffer a byte at a time is several times slower.
        yBytes = fill(y, yBytes);
        uBytes = fill(u, uBytes);
        vBytes = fill(v, vBytes);
        byte[] ya = yBytes, ua = uBytes, va = vBytes;
        out.clear();
        int w = width, h = height;
        byte[] row = rowBytes.length == w * 4 ? rowBytes : (rowBytes = new byte[w * 4]);
        for (int j = 0; j < h; j++) {
            int yBase = j * yRow, uvBase = (j >> 1) * uvRow;
            for (int i = 0; i < w; i++) {
                int yy = (ya[yBase + i * yPix] & 0xff) - 16;
                int uvIndex = uvBase + (i >> 1) * uvPix;
                int uu = (ua[uvIndex] & 0xff) - 128;
                int vv = (va[uvIndex] & 0xff) - 128;
                int c = 1192 * (yy < 0 ? 0 : yy);
                int rr = (c + 1634 * vv) >> 10;
                int gg = (c - 833 * vv - 400 * uu) >> 10;
                int bb = (c + 2066 * uu) >> 10;
                int o = i * 4;
                row[o] = (byte) (rr < 0 ? 0 : rr > 255 ? 255 : rr);
                row[o + 1] = (byte) (gg < 0 ? 0 : gg > 255 ? 255 : gg);
                row[o + 2] = (byte) (bb < 0 ? 0 : bb > 255 ? 255 : bb);
                row[o + 3] = (byte) 255;
            }
            out.put(row);
        }
    }

    private byte[] yBytes = new byte[0], uBytes = new byte[0], vBytes = new byte[0], rowBytes = new byte[0];

    private static byte[] fill(ByteBuffer plane, byte[] into) {
        plane.rewind();
        int n = plane.remaining();
        // The chroma planes' last row can be one byte short of a full stride; pad so indexing is safe.
        byte[] bytes = into.length >= n + 2 ? into : new byte[n + 2];
        plane.get(bytes, 0, n);
        return bytes;
    }

    /** Null while all is well; otherwise why there are no frames. */
    public String error() { return error; }

    public String describe() { return description; }

    public int width() { return width; }
    public int height() { return height; }
    public float[] intrinsics() { return new float[] {fx, fy, cx, cy}; }
    /** Clockwise degrees the image is turned from upright on the screen: 0 or 180 in landscape. */
    public int rotation() { return rotation; }
    public int frameCount() { return count; }
    public float convertMs() { return convertNanos / 1e6f; }

    /** The newest finished frame's buffer index, or -1 before the first. */
    public int latest() {
        long now = SystemClock.elapsedRealtimeNanos();
        deferUntil = 0;
        if (now - lastRequest < 115000000L) fullRateUntil = now + 250000000L;
        lastRequest = now;
        int index = published;
        // Frames retained during a long gap must not act as new hand input.
        return index >= 0 && now - lastConverted > 120000000L ? -1 : index;
    }
    public ByteBuffer frame(int index) { return frames[index]; }
    public long stamp(int index) { return stamps[index]; }

    public void close() {
        handler.post(() -> {
            try { if (session != null) session.close(); } catch (Throwable ignored) { }
            if (device != null) device.close();
            if (reader != null) reader.close();
            session = null; device = null; reader = null;
        });
        thread.quitSafely();
    }
}
