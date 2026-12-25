package com.bombayblues.bridge;

import android.app.Activity;
import android.app.Presentation;
import android.content.Context;
import android.graphics.PixelFormat;
import android.hardware.display.DisplayManager;
import android.hardware.display.VirtualDisplay;
import android.media.Image;
import android.media.ImageReader;
import android.net.Uri;
import android.os.SystemClock;
import android.view.*;
import android.view.inputmethod.EditorInfo;
import android.view.inputmethod.InputConnection;
import android.webkit.*;
import java.nio.ByteBuffer;

// A private display contains only the browser. Never project the phone screen.
// UI ownership and input stay on Android's main thread. Unity polls the newest
// buffer on demand, with one reusable direct buffer per open window.
public final class BBBrowser {
    private static final int W=1024,H=640;
    private final Activity owner;
    private volatile boolean closed;
    private volatile String message="Opening browser…";
    private volatile String location="";
    private volatile boolean typing;
    private Presentation panel;
    private WebView web;
    private VirtualDisplay display;
    private ImageReader reader;
    private ByteBuffer frame;
    private final Object lock=new Object();

    public BBBrowser(Activity activity) { owner=activity; }
    public String status(){ return message; }
    public String address(){ return location; }
    public boolean editing(){ return typing; }

    private static boolean allowed(Uri uri){
        return uri!=null && "https".equalsIgnoreCase(uri.getScheme()) &&
            uri.getHost()!=null && !uri.getHost().isEmpty() && uri.getUserInfo()==null &&
            !uri.toString().contains("\\");
    }
    public void start(String url) {
        owner.runOnUiThread(()->{
            if(closed || web!=null) return;
            try {
                DisplayManager dm=(DisplayManager)owner.getSystemService(Context.DISPLAY_SERVICE);
                synchronized(lock) {
                    reader=ImageReader.newInstance(W,H,PixelFormat.RGBA_8888,3);
                    frame=ByteBuffer.allocateDirect(W*H*4);
                }
                display=dm.createVirtualDisplay("Bombay Blues Browser",W,H,160,reader.getSurface(),
                    DisplayManager.VIRTUAL_DISPLAY_FLAG_PRESENTATION | DisplayManager.VIRTUAL_DISPLAY_FLAG_OWN_CONTENT_ONLY);
                if(display==null) throw new IllegalStateException();
                panel=new Presentation(owner,display.getDisplay());
                web=new WebView(panel.getContext());
                WebSettings settings=web.getSettings();
                settings.setAllowFileAccess(false);
                settings.setAllowContentAccess(false);
                settings.setMixedContentMode(WebSettings.MIXED_CONTENT_NEVER_ALLOW);
                settings.setJavaScriptCanOpenWindowsAutomatically(false);
                settings.setGeolocationEnabled(false);
                settings.setJavaScriptEnabled(true);
                settings.setDomStorageEnabled(true);
                settings.setMediaPlaybackRequiresUserGesture(true);
                settings.setUseWideViewPort(true);
                settings.setLoadWithOverviewMode(true);
                settings.setBuiltInZoomControls(true);
                settings.setDisplayZoomControls(false);
                CookieManager.getInstance().setAcceptThirdPartyCookies(web,false);
                web.setWebViewClient(new WebViewClient(){
                    @Override public boolean shouldOverrideUrlLoading(WebView v,WebResourceRequest request){
                        if(allowed(request.getUrl())) return false;
                        if(request.isForMainFrame()) message="Only HTTPS pages can open here";
                        return true;
                    }
                    @Override public void onPageStarted(WebView v,String url,android.graphics.Bitmap icon){
                        location=url; message="Loading…"; typing=false;
                    }
                    @Override public void onPageFinished(WebView v,String url){
                        location=url; if("Loading…".equals(message)) message="";
                    }
                    @Override public void onReceivedError(WebView v, WebResourceRequest req, WebResourceError err){
                        if(req.isForMainFrame()) message="Could not load page. Check the address or connection.";
                    }
                    @Override public boolean onRenderProcessGone(WebView v,RenderProcessGoneDetail detail){
                        message="Web renderer stopped. Close and reopen Browser.";
                        dispose(); return true;
                    }
                });
                web.setWebChromeClient(new WebChromeClient(){
                    @Override public void onPermissionRequest(PermissionRequest r){ r.deny(); }
                });
                web.setDownloadListener((u,a,c,t,n)->message="Downloads are unavailable in this window");
                panel.setContentView(web);
                panel.getWindow().setSoftInputMode(WindowManager.LayoutParams.SOFT_INPUT_STATE_ALWAYS_HIDDEN);
                panel.show();
                web.requestFocus();
                if(allowed(Uri.parse(url))) web.loadUrl(url);
                else message="Enter an HTTPS address";
            } catch(RuntimeException ex){ message="Browser unavailable. Check Android System WebView."; dispose(); }
        });
    }
    public ByteBuffer latest() {
        synchronized(lock) {
            if(reader==null || closed) return null;
            try (Image img=reader.acquireLatestImage()) {
                if(img==null) return null;
                Image.Plane plane=img.getPlanes()[0];
                if(plane.getPixelStride()!=4 || img.getWidth()!=W || img.getHeight()!=H) {
                    message="Unsupported display format"; return null;
                }
                ByteBuffer source=plane.getBuffer();
                frame.clear();
                int stride=plane.getRowStride();
                if(stride==W*4) {
                    source.limit(W*H*4);
                    frame.put(source);
                } else {
                    for(int y=0;y<H;y++){
                        source.limit(y*stride+W*4);
                        source.position(y*stride);
                        frame.put(source);
                    }
                }
                frame.rewind();
                return frame;
            } catch(RuntimeException e){ message="Page display interrupted"; return null; }
        }
    }
    public void press(float x,float y) {
        owner.runOnUiThread(()->{
            if(closed || web==null) return;
            long t=SystemClock.uptimeMillis();
            web.requestFocus();
            for(int i=0;i<2;i++){
                MotionEvent event=MotionEvent.obtain(t,t+i,i==0?MotionEvent.ACTION_DOWN:MotionEvent.ACTION_UP,
                    x*web.getWidth(),y*web.getHeight(),0);
                event.setSource(InputDevice.SOURCE_TOUCHSCREEN);
                try { web.dispatchTouchEvent(event); } finally { event.recycle(); }
            }
            web.postDelayed(()->{ if(!closed && web!=null) typing=web.onCheckIsTextEditor(); },220);
        });
    }
    public void command(String action,String value) {
        owner.runOnUiThread(()->{
            if(closed || web==null) return;
            try {
                switch(action){
                case "go":
                    if(allowed(Uri.parse(value))) web.loadUrl(value);
                    else message="Only HTTPS addresses are supported";
                    break;
                case "back": if(web.canGoBack()) web.goBack(); break;
                case "forward": if(web.canGoForward()) web.goForward(); break;
                case "refresh": web.reload(); break;
                case "up": web.pageUp(false); break;
                case "down": web.pageDown(false); break;
                case "+": web.zoomIn(); break;
                case "-": web.zoomOut(); break;
                case "type":
                    InputConnection input=web.onCreateInputConnection(new EditorInfo());
                    if(input==null){ message="Select a text field first"; return; }
                    if(value.equals("Delete")) input.deleteSurroundingText(1,0);
                    else if(value.equals("Enter")){
                        web.dispatchKeyEvent(new KeyEvent(KeyEvent.ACTION_DOWN,KeyEvent.KEYCODE_ENTER));
                        web.dispatchKeyEvent(new KeyEvent(KeyEvent.ACTION_UP,KeyEvent.KEYCODE_ENTER));
                        typing=false;
                    } else input.commitText(value,1);
                    break;
                }
            } catch(RuntimeException ex){ message="Action unavailable on this page"; }
        });
    }
    public void close(){ closed=true; owner.runOnUiThread(this::dispose); }
    private void dispose(){
        closed=true;
        if(panel!=null) { try { panel.dismiss(); } catch(RuntimeException ignored){} panel=null; }
        if(web!=null) { web.destroy(); web=null; }
        if(display!=null) { display.release(); display=null; }
        synchronized(lock){ if(reader!=null) reader.close(); reader=null; frame=null; }
    }
}
