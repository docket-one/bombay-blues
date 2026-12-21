package com.bombayblues.bridge;

import android.Manifest;
import android.app.Activity;
import android.content.*;
import android.database.Cursor;
import android.media.AudioManager;
import android.net.Uri;
import android.os.*;
import android.provider.ContactsContract.CommonDataKinds.Phone;
import android.speech.*;
import android.view.KeyEvent;
import java.util.ArrayList;

// Only the selected phone row is read. No contacts permission, SMS permission or network service.
public final class BBCompanion extends Activity {
    private static final int LIMIT = 5;
    private static volatile String status = "";
    private static volatile String draft = "";
    private static volatile String partial = "";
    public static String partial() { return partial; }
    private static SpeechRecognizer recognizer;
    private static SharedPreferences saved(Context c) {
        return c.getSharedPreferences("bb_favourites", MODE_PRIVATE);
    }
    public static String name(Activity a, int i) {
        return saved(a).getString("name"+i, "");
    }
    public static void remove(Activity a, int i) {
        saved(a).edit().remove("name"+i).remove("number"+i).apply();
    }
    public static String status() { return status; }
    public static String draft() { return draft; }
    public static void pick(Activity a) {
        status = "Choose a phone number";
        a.startActivity(new Intent(a, BBCompanion.class));
    }
    @Override protected void onCreate(Bundle b) {
        super.onCreate(b);
        if (b != null) return;
        try {
            startActivityForResult(new Intent(Intent.ACTION_PICK, Phone.CONTENT_URI), 1);
        } catch (RuntimeException ex) { status = "No contacts picker available"; finish(); }
    }
    @Override protected void onActivityResult(int request, int result, Intent data) {
        super.onActivityResult(request,result,data);
        status = "No contact added";
        try {
            if (request != 1 || result != RESULT_OK || data == null || data.getData() == null) return;
            if (!"com.android.contacts".equals(data.getData().getAuthority())) return;
            try (Cursor row = getContentResolver().query(data.getData(),
                    new String[]{Phone.DISPLAY_NAME,Phone.NUMBER},null,null,null)) {
                if (row == null || !row.moveToFirst()) return;
                String number = android.telephony.PhoneNumberUtils.normalizeNumber(row.getString(1));
                if (!number.matches("[+]?[0-9]{3,18}")) return;
                String label = row.getString(0);
                int free = -1;
                for (int i = 0; i < LIMIT; i++) {
                    if (number.equals(saved(this).getString("number"+i, ""))) {
                        status = "Already in Friends"; return;
                    }
                    if (free < 0 && name(this,i).isEmpty()) free = i;
                }
                if (free < 0) { status = "Remove a friend to add another"; return; }
                saved(this).edit().putString("name"+free,label == null || label.isEmpty() ? number : label)
                    .putString("number"+free,number).apply();
                status = "Added to Friends";
            }
        } catch (RuntimeException ex) { status = "Could not read selection"; }
        finally { finish(); }
    }
    public static boolean compose(Activity a, int slot) {
        String number = saved(a).getString("number"+slot,"");
        if (number.isEmpty() || draft.isEmpty()) return false;
        try {
            a.startActivity(new Intent(Intent.ACTION_SENDTO, Uri.fromParts("smsto",number,null))
                .putExtra("sms_body",draft));
            return true;
        } catch (RuntimeException ex) { return false; }
    }
    public static boolean key(Activity a, int code) {
        if (code != KeyEvent.KEYCODE_MEDIA_PLAY_PAUSE && code != KeyEvent.KEYCODE_MEDIA_NEXT &&
                code != KeyEvent.KEYCODE_MEDIA_PREVIOUS) return false;
        try {
            AudioManager audio = (AudioManager)a.getSystemService(AUDIO_SERVICE);
            audio.dispatchMediaKeyEvent(new KeyEvent(KeyEvent.ACTION_DOWN,code));
            audio.dispatchMediaKeyEvent(new KeyEvent(KeyEvent.ACTION_UP,code));
            return true;
        } catch (RuntimeException ex) { return false; }
    }
    private static void release() {
        SpeechRecognizer old = recognizer;
        recognizer = null;
        partial = "";
        if (old != null) old.destroy();
    }
    public static void clear(Activity a) {
        a.runOnUiThread(() -> { release(); draft = ""; status = ""; });
    }
    public static void listen(Activity a) {
        a.runOnUiThread(() -> {
            release();
            draft = "";
            try {
                if (Build.VERSION.SDK_INT < 31 || !SpeechRecognizer.isOnDeviceRecognitionAvailable(a)) {
                    status = "On-device dictation unavailable"; return;
                }
                if (a.checkSelfPermission(Manifest.permission.RECORD_AUDIO) != 0) {
                    status = "Allow microphone, then tap Dictate";
                    a.requestPermissions(new String[]{Manifest.permission.RECORD_AUDIO}, 4831);
                    return;
                }
                SpeechRecognizer session = SpeechRecognizer.createOnDeviceSpeechRecognizer(a);
                recognizer = session;
                session.setRecognitionListener(new RecognitionListener() {
                    public void onResults(Bundle b) {
                        if (recognizer != session) return;
                        ArrayList<String> words = b.getStringArrayList(SpeechRecognizer.RESULTS_RECOGNITION);
                        draft = words == null || words.isEmpty() ? "" : words.get(0).trim();
                        status = draft.isEmpty() ? "Please try again" : "Review and edit in Messages";
                        release();
                    }
                    public void onError(int error) {
                        if (recognizer != session) return;
                        status = "No transcript. Check offline language.";
                        release();
                    }
                    public void onReadyForSpeech(Bundle b) {}
                    public void onBeginningOfSpeech() {}
                    public void onRmsChanged(float value) {}
                    public void onBufferReceived(byte[] bytes) {}
                    public void onEndOfSpeech() { if (recognizer==session) status="Transcribing…"; }
                    public void onPartialResults(Bundle b) {
                        if (recognizer != session || b == null) return;
                        ArrayList<String> words=b.getStringArrayList(SpeechRecognizer.RESULTS_RECOGNITION);
                        if (words!=null && !words.isEmpty()) partial=words.get(0);
                    }
                    public void onEvent(int code, Bundle b) {}
                });
                status = "Listening…";
                session.startListening(new Intent(RecognizerIntent.ACTION_RECOGNIZE_SPEECH)
                    .putExtra(RecognizerIntent.EXTRA_LANGUAGE_MODEL,RecognizerIntent.LANGUAGE_MODEL_FREE_FORM)
                    .putExtra(RecognizerIntent.EXTRA_PARTIAL_RESULTS,true)
                    .putExtra(RecognizerIntent.EXTRA_PREFER_OFFLINE,true));
                new Handler(Looper.getMainLooper()).postDelayed(() -> {
                    if (session == recognizer) { release(); status = "Timed out. Tap Dictate again."; }
                },15000);
            } catch (RuntimeException e) { release(); status = "Dictation unavailable"; }
        });
    }
}
