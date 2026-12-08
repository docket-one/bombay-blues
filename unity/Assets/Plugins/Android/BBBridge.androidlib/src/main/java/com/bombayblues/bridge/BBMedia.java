package com.bombayblues.bridge;

import android.content.ContentUris;
import android.content.Context;
import android.database.Cursor;
import android.graphics.Bitmap;
import android.net.Uri;
import android.provider.MediaStore;
import android.util.Log;
import android.util.Size;

import java.io.File;
import java.io.FileOutputStream;

// The phone's videos for Cinema (MediaLibrary on the C# side): MediaStore's video table, newest first,
// and thumbnails made in the background into the app's cache. Needs READ_MEDIA_VIDEO (Android 13+) or
// READ_EXTERNAL_STORAGE (12 and below), asked for by Unity just in time.
public final class BBMedia {
    private static final String TAG = "BBMedia";

    private BBMedia() {}

    // One line per video: id, title, duration ms, width, height, path; tab-separated.
    public static String videos(Context context, int max) {
        StringBuilder out = new StringBuilder();
        String[] projection = {
            MediaStore.Video.Media._ID, MediaStore.Video.Media.DISPLAY_NAME, MediaStore.Video.Media.TITLE,
            MediaStore.Video.Media.DURATION, MediaStore.Video.Media.WIDTH, MediaStore.Video.Media.HEIGHT,
            MediaStore.Video.Media.DATA,
        };
        try (Cursor cursor = context.getContentResolver().query(MediaStore.Video.Media.EXTERNAL_CONTENT_URI, projection,
                null, null, MediaStore.Video.Media.DATE_ADDED + " DESC")) {
            if (cursor == null) return "";
            int count = 0;
            while (cursor.moveToNext() && count < max) {
                String path = cursor.getString(6);
                if (path == null || !new File(path).canRead()) continue;
                String title = cursor.getString(2);
                if (title == null || title.isEmpty()) title = cursor.getString(1);
                out.append(cursor.getLong(0)).append('\t')
                   .append(clean(title)).append('\t')
                   .append(cursor.getLong(3)).append('\t')
                   .append(cursor.getInt(4)).append('\t')
                   .append(cursor.getInt(5)).append('\t')
                   .append(path).append('\n');
                count++;
            }
        } catch (Exception e) {
            Log.w(TAG, "Couldn't list videos: " + e);
        }
        return out.toString();
    }

    private static String clean(String s) {
        return s.replace('\t', ' ').replace('\n', ' ');
    }

    // Makes each missing thumbnail (thumb_<id>.jpg in dir, 384x216) on a background thread.
    public static void thumbnails(final Context context, final long[] ids, final String dir) {
        new Thread(() -> {
            File folder = new File(dir);
            folder.mkdirs();
            for (long id : ids) {
                File file = new File(folder, "thumb_" + id + ".jpg");
                if (file.exists()) continue;
                File temp = new File(folder, "thumb_" + id + ".part");
                try {
                    Uri uri = ContentUris.withAppendedId(MediaStore.Video.Media.EXTERNAL_CONTENT_URI, id);
                    Bitmap bitmap = context.getContentResolver().loadThumbnail(uri, new Size(384, 216), null);
                    try (FileOutputStream stream = new FileOutputStream(temp)) {
                        bitmap.compress(Bitmap.CompressFormat.JPEG, 85, stream);
                    }
                    bitmap.recycle();
                    temp.renameTo(file);
                } catch (Exception e) {
                    Log.w(TAG, "No thumbnail for " + id + ": " + e);
                    temp.delete();
                }
            }
        }, "BBMedia thumbnails").start();
    }
}
