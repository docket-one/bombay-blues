package com.bombayblues.bridge;

import android.app.Activity;
import android.content.*;
import android.content.pm.ResolveInfo;
import android.database.Cursor;
import android.net.Uri;
import android.os.Bundle;
import android.provider.DocumentsContract;
import android.provider.DocumentsContract.Document;
import java.util.*;
import java.util.concurrent.Executors;
import java.util.concurrent.ExecutorService;

// A session-only view of an explicitly selected tree or the phone's launchable activities.
// Handles stay on Android. Unity receives just the current page's text, never a URI.
public final class BBAccess extends Activity {
    private static final ExecutorService worker = Executors.newSingleThreadExecutor();
    private static final int SIZE = 4;
    private static final class Item {
        String label, type;
        Uri uri;
        ComponentName component;
        boolean folder() { return Document.MIME_TYPE_DIR.equals(type); }
    }
    private static List<Item> items = Collections.emptyList();
    private static final Deque<Uri> path = new ArrayDeque<>();
    private static int generation, version, page;
    private static String message = "";
    private static boolean loading;
    private static int picker = -1;
    private static void changed(String text) { message = text; version++; }
    public static synchronized void reset() {
        generation++;
        loading = false;
        page = 0;
        path.clear();
        items = Collections.emptyList();
        changed("");
    }
    public static synchronized int revision() { return version; }
    public static synchronized String status() { return message; }
    public static synchronized String label(int row) {
        int i = page*SIZE+row;
        if (loading || row<0 || row>=SIZE || i>=items.size()) return "";
        Item item = items.get(i);
        return (item.folder() ? "Folder · " : "")+item.label;
    }
    public static synchronized int flags() {
        return (page>0 ? 1:0) | ((page+1)*SIZE<items.size()?2:0) | (path.size()>1?4:0);
    }
    private static boolean open(Activity a, Intent intent) {
        try { a.startActivity(intent); return true; }
        catch (RuntimeException ex) { changed("No compatible app found"); return false; }
    }
    public static synchronized void action(Activity a,int code) {
        if (loading) return;
        if (code==10 || code==11) {
            changed("Return with Android Back");
            open(a,new Intent(Intent.ACTION_VIEW,Uri.parse(code==10 ?
                "https://www.google.com/" : "https://www.youtube.com/")));
        } else if (code==12) {
            reset();
            load(a.getApplicationContext(),null);
        } else if (code==13 || code==14) {
            reset();
            picker=generation;
            changed("Choose on your phone");
            open(a,new Intent(a,BBAccess.class).putExtra("folder",code==13).putExtra("generation",picker));
        } else if (code==15 && path.size()>1) {
            path.pop(); load(a.getApplicationContext(),path.peek());
        } else if (code==16 || code==17) {
            page=Math.min(Math.max(0,(items.size()-1)/SIZE),Math.max(0,page+(code==16?-1:1)));
            refresh();
        } else if (code>=0 && code<SIZE && page*SIZE+code<items.size()) {
            Item item=items.get(page*SIZE+code);
            if (item.folder()) {
                path.push(item.uri); load(a.getApplicationContext(),item.uri);
            } else if (item.component!=null) {
                open(a,Intent.makeMainActivity(item.component).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK));
            } else view(a,item.uri,item.type);
        }
    }
    private static void view(Activity a,Uri file,String type) {
        open(a,new Intent(Intent.ACTION_VIEW).setDataAndType(file,type==null?"*/*":type)
            .addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION));
    }
    private static void refresh() {
        changed(items.isEmpty() ? "No items" : "Page "+(page+1)+" of "+((items.size()+SIZE-1)/SIZE));
    }
    private static void load(Context context, Uri folder) {
        final int ticket=++generation;
        loading=true;
        items=Collections.emptyList();
        page=0;
        changed("Loading…");
        worker.execute(()->{
            List<Item> result=new ArrayList<>();
            boolean failed=false;
            try {
                if (folder==null) {
                    Intent main=new Intent(Intent.ACTION_MAIN).addCategory(Intent.CATEGORY_LAUNCHER);
                    for (ResolveInfo info:context.getPackageManager().queryIntentActivities(main,0)) {
                        if (!info.activityInfo.exported || context.getPackageName().equals(info.activityInfo.packageName)) continue;
                        Item item=new Item();
                        item.label=info.loadLabel(context.getPackageManager()).toString();
                        item.component=new ComponentName(info.activityInfo.packageName,info.activityInfo.name);
                        result.add(item);
                    }
                } else {
                    Uri children=DocumentsContract.buildChildDocumentsUriUsingTree(folder,DocumentsContract.getDocumentId(folder));
                    try (Cursor cursor=context.getContentResolver().query(children,
                        new String[]{Document.COLUMN_DOCUMENT_ID, Document.COLUMN_DISPLAY_NAME,Document.COLUMN_MIME_TYPE},
                        null,null,null)) {
                        if (cursor==null) throw new IllegalStateException();
                        while(cursor.moveToNext()) {
                            Item item=new Item();
                            item.uri=DocumentsContract.buildDocumentUriUsingTree(folder,cursor.getString(0));
                            item.label=cursor.getString(1);
                            item.type=cursor.getString(2);
                            if (item.label!=null) result.add(item);
                        }
                    }
                }
                result.sort((x,y)->x.folder()!=y.folder() ? (x.folder()?-1:1) : x.label.compareToIgnoreCase(y.label));
            } catch (RuntimeException ex) { failed=true; }
            synchronized(BBAccess.class) {
                if (ticket!=generation) return;
                loading=false;
                if (failed) changed("Access unavailable. Try again.");
                else { items=result; refresh(); }
            }
        });
    }
    @Override protected void onCreate(Bundle saved) {
        super.onCreate(saved);
        if (saved!=null) return;
        Intent intent=getIntent().getBooleanExtra("folder",false) ?
            new Intent(Intent.ACTION_OPEN_DOCUMENT_TREE) :
            new Intent(Intent.ACTION_OPEN_DOCUMENT).setType("*/*").addCategory(Intent.CATEGORY_OPENABLE);
        try { startActivityForResult(intent.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION),1); }
        catch (RuntimeException ex) { synchronized(BBAccess.class){ changed("No file picker available"); } finish(); }
    }
    @Override protected void onActivityResult(int code,int result,Intent data) {
        super.onActivityResult(code,result,data);
        synchronized(BBAccess.class) {
            try {
                if (picker!=generation || picker!=getIntent().getIntExtra("generation",-1)) return;
                if (result!=RESULT_OK || data==null || data.getData()==null) { changed("Selection cancelled"); return; }
                Uri uri=data.getData();
                if (!"content".equals(uri.getScheme())) { changed("Unsupported source"); return; }
                if (getIntent().getBooleanExtra("folder",false)) {
                    path.push(DocumentsContract.buildDocumentUriUsingTree(uri,DocumentsContract.getTreeDocumentId(uri)));
                    load(getApplicationContext(),path.peek());
                } else {
                    changed("Choose a file or folder");
                    view(this,uri,getContentResolver().getType(uri));
                }
            } catch (RuntimeException ex) { changed("Could not open selection"); }
            finally { finish(); }
        }
    }
}
