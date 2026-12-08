package com.bombayblues.vrprobe;

import android.app.Notification;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.app.Service;
import android.content.Intent;
import android.content.pm.ServiceInfo;
import android.media.projection.MediaProjection;
import android.media.projection.MediaProjectionManager;
import android.os.IBinder;
import android.widget.Toast;

/** Holds the screen-capture session. Android requires a foreground service for it. */
public class ProjectionService extends Service {
    static final String EXTRA_CODE = "code";
    static final String EXTRA_DATA = "data";
    static final String ACTION_STOP = "stop";

    @Override
    public int onStartCommand(Intent intent, int flags, int startId) {
        if (intent == null || ACTION_STOP.equals(intent.getAction())) {
            Probe.stopAll();
            return START_NOT_STICKY;
        }
        Probe.service = this;

        NotificationManager nm = getSystemService(NotificationManager.class);
        nm.createNotificationChannel(new NotificationChannel("probe", "VR Probe", NotificationManager.IMPORTANCE_LOW));
        PendingIntent stop = PendingIntent.getService(this, 1,
                new Intent(this, ProjectionService.class).setAction(ACTION_STOP), PendingIntent.FLAG_IMMUTABLE);
        Notification n = new Notification.Builder(this, "probe")
                .setContentTitle("VR Probe is mirroring")
                .setContentText("Tap the VR view or Stop to end")
                .setSmallIcon(android.R.drawable.ic_menu_view)
                .addAction(new Notification.Action.Builder(null, "Stop", stop).build())
                .build();
        startForeground(1, n, ServiceInfo.FOREGROUND_SERVICE_TYPE_MEDIA_PROJECTION);

        int code = intent.getIntExtra(EXTRA_CODE, 0);
        Intent data = intent.getParcelableExtra(EXTRA_DATA, Intent.class);
        MediaProjectionManager mpm = getSystemService(MediaProjectionManager.class);
        MediaProjection mp = mpm.getMediaProjection(code, data);
        if (mp == null) {
            Toast.makeText(this, "Capture was not allowed", Toast.LENGTH_LONG).show();
            finish();
            return START_NOT_STICKY;
        }
        mp.registerCallback(new MediaProjection.Callback() {
            @Override public void onStop() {
                Probe.visibility = "stopped by system";
                Probe.stopAll();
            }
            @Override public void onCapturedContentResize(int width, int height) {
                Probe.onContentResize(width, height);
            }
            @Override public void onCapturedContentVisibilityChanged(boolean isVisible) {
                Probe.visibility = isVisible ? "visible" : "HIDDEN";
            }
        }, Probe.main);
        Probe.projection = mp;

        if (Probe.a11y == null) {
            Toast.makeText(this, "Turn on the VR Probe accessibility service first", Toast.LENGTH_LONG).show();
            Probe.stopAll();
            return START_NOT_STICKY;
        }
        // Give the system a moment to bring the chosen app to the front, then cover it.
        Probe.main.postDelayed(() -> { if (Probe.a11y != null && Probe.projection != null) Probe.a11y.showMirror(); }, 1200);
        return START_NOT_STICKY;
    }

    void finish() {
        stopForeground(STOP_FOREGROUND_REMOVE);
        stopSelf();
        Probe.service = null;
    }

    @Override public IBinder onBind(Intent intent) { return null; }
}
