package com.bombayblues.vrprobe;

import android.app.Activity;
import android.content.Intent;
import android.media.projection.MediaProjectionManager;
import android.os.Bundle;
import android.provider.Settings;
import android.widget.Button;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.TextView;

public class MainActivity extends Activity {
    private static final int REQ_CAPTURE = 7;
    private TextView status;

    @Override protected void onCreate(Bundle b) {
        super.onCreate(b);
        if (checkSelfPermission(android.Manifest.permission.POST_NOTIFICATIONS) != 0) {
            requestPermissions(new String[]{android.Manifest.permission.POST_NOTIFICATIONS}, 1);
        }
        LinearLayout col = new LinearLayout(this);
        col.setOrientation(LinearLayout.VERTICAL);
        int pad = (int) (20 * getResources().getDisplayMetrics().density);
        col.setPadding(pad, pad * 2, pad, pad);

        status = new TextView(this);
        status.setTextSize(15);
        col.addView(status);

        col.addView(header("Step 1"));
        col.addView(button("Turn on Bombay Blues in Accessibility",
                () -> startActivity(new Intent(Settings.ACTION_ACCESSIBILITY_SETTINGS))));

        col.addView(header("Step 2: keep the phone sideways"));
        col.addView(note("Locks the screen to landscape so split screen is always left/right. Needs the 'Modify system settings' toggle once."));
        col.addView(button("Lock landscape", () -> setLandscapeLock(true)));
        col.addView(button("Unlock rotation", () -> setLandscapeLock(false)));

        col.addView(header("Test 1: your phone in VR"));
        col.addView(note("Pick \"A single app\" in the next prompt, then choose an app (YouTube is a good first try). The VR view covers it. Watch the green numbers: if 'app frames in' stays above 0 while a video plays, the idea works."));
        col.addView(button("Mirror an app in VR", this::askCapture));

        col.addView(header("Test 2: OTT in one eye"));
        col.addView(note("Opens a black half-screen and asks Android to put the OTT app in the other half."));
        col.addView(button("Netflix", () -> stage("com.netflix.mediaclient")));
        col.addView(button("Prime Video", () -> stage("com.amazon.avod.thirdpartyclient")));
        col.addView(button("JioHotstar", () -> stage("in.startv.hotstar")));
        col.addView(button("YouTube", () -> stage("com.google.android.youtube")));

        ScrollView sv = new ScrollView(this);
        sv.addView(col);
        // Android 15+ draws apps edge to edge, so keep the content clear of the title and system bars.
        sv.setOnApplyWindowInsetsListener((v, insets) -> {
            android.graphics.Insets bars = insets.getInsets(android.view.WindowInsets.Type.systemBars());
            col.setPadding(pad, bars.top + pad * 3, pad, bars.bottom + pad);
            return insets;
        });
        setContentView(sv);
    }

    @Override protected void onResume() {
        super.onResume();
        status.setText(Probe.a11y != null ? "Accessibility: ON" : "Accessibility: OFF — do Step 1 first");
    }

    private void askCapture() {
        MediaProjectionManager mpm = getSystemService(MediaProjectionManager.class);
        startActivityForResult(mpm.createScreenCaptureIntent(), REQ_CAPTURE);
    }

    @Override protected void onActivityResult(int req, int result, Intent data) {
        super.onActivityResult(req, result, data);
        if (req != REQ_CAPTURE || result != RESULT_OK || data == null) return;
        Intent svc = new Intent(this, ProjectionService.class)
                .putExtra(ProjectionService.EXTRA_CODE, result)
                .putExtra(ProjectionService.EXTRA_DATA, data);
        startForegroundService(svc);
    }

    private void setLandscapeLock(boolean lock) {
        if (!Settings.System.canWrite(this)) {
            startActivity(new Intent(Settings.ACTION_MANAGE_WRITE_SETTINGS,
                    android.net.Uri.parse("package:" + getPackageName())));
            return;
        }
        Settings.System.putInt(getContentResolver(), Settings.System.ACCELEROMETER_ROTATION, lock ? 0 : 1);
        if (lock) Settings.System.putInt(getContentResolver(), Settings.System.USER_ROTATION, android.view.Surface.ROTATION_90);
        android.widget.Toast.makeText(this, lock ? "Locked to landscape" : "Auto-rotate on", android.widget.Toast.LENGTH_SHORT).show();
    }

    private void stage(String pkg) {
        startActivity(new Intent(this, BlackStageActivity.class).putExtra(BlackStageActivity.EXTRA_PKG, pkg));
    }

    private TextView header(String s) {
        TextView t = new TextView(this);
        t.setText(s);
        t.setTextSize(17);
        t.setPadding(0, 40, 0, 8);
        return t;
    }

    private TextView note(String s) {
        TextView t = new TextView(this);
        t.setText(s);
        t.setTextSize(13);
        t.setPadding(0, 0, 0, 8);
        return t;
    }

    private Button button(String label, Runnable r) {
        Button btn = new Button(this);
        btn.setText(label);
        btn.setAllCaps(false);
        btn.setOnClickListener(v -> r.run());
        return btn;
    }
}
