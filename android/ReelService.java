package com.pavanxml.jarvisvoice;

import android.accessibilityservice.AccessibilityService;
import android.accessibilityservice.GestureDescription;
import android.content.Intent;
import android.graphics.Path;
import android.graphics.Rect;
import android.os.Build;
import android.util.DisplayMetrics;
import android.view.WindowManager;
import android.view.accessibility.AccessibilityEvent;

// No node access, screen captures or continuous scrolling. Watch app transitions,
// including exits, and retain only an eligibility flag for the current window.
public final class ReelService extends AccessibilityService {
    private static volatile ReelService active;
    private boolean eligible,busy;
    interface Result { void done(String message); }
    static boolean enabled(){return active!=null;}
    @Override protected void onServiceConnected(){active=this;eligible=false;}
    @Override public void onAccessibilityEvent(AccessibilityEvent e){
        if(e.getEventType()!=AccessibilityEvent.TYPE_WINDOW_STATE_CHANGED)return;
        CharSequence pkg=e.getPackageName();
        eligible=pkg!=null&&DeviceRequest.reelApp(pkg.toString())&&CallControl.unlocked(this);
    }
    @Override public void onInterrupt(){eligible=false;}
    @Override public boolean onUnbind(Intent intent){disconnect();return super.onUnbind(intent);}
    @Override public void onDestroy(){disconnect();super.onDestroy();}
    private void disconnect(){eligible=false;if(active==this)active=null;}
    static void move(boolean next,Result result){
        ReelService service=active;
        if(service==null){result.done("Enable reel controls in Jarvis settings first.");return;}
        if(!service.eligible||!WakeService.readyForGesture()){
            result.done("Open a reel or short in a supported app first.");return;
        }
        try{service.swipe(next,result);}
        catch(RuntimeException ex){service.busy=false;result.done("Android could not start the swipe.");}
    }
    static GestureDescription gesture(Rect bounds,boolean next){
        float x=bounds.left+bounds.width()*.43f;
        float top=bounds.top+bounds.height()*.26f,bottom=bounds.top+bounds.height()*.72f;
        Path path=new Path();
        path.moveTo(x,next?bottom:top);path.lineTo(x,next?top:bottom);
        return new GestureDescription.Builder()
            .addStroke(new GestureDescription.StrokeDescription(path,0,265)).build();
    }
    @SuppressWarnings("deprecation")
    private void swipe(boolean next,Result result){
        if(busy){result.done("Wait for the current swipe.");return;}
        WindowManager wm=getSystemService(WindowManager.class);
        Rect bounds;
        if(Build.VERSION.SDK_INT>=30)bounds=wm.getCurrentWindowMetrics().getBounds();
        else{
            DisplayMetrics metrics=new DisplayMetrics();
            wm.getDefaultDisplay().getRealMetrics(metrics);
            bounds=new Rect(0,0,metrics.widthPixels,metrics.heightPixels);
        }
        if(bounds.width()>=bounds.height()){result.done("Hold your phone upright first.");return;}
        GestureDescription swipe=gesture(bounds,next);
        busy=true;
        if(!dispatchGesture(swipe,new GestureResultCallback(){
            @Override public void onCompleted(GestureDescription g){busy=false;result.done(next?"Swiped up.":"Swiped down.");}
            @Override public void onCancelled(GestureDescription g){busy=false;result.done("Swipe cancelled.");}
        },null)){busy=false;result.done("Swipe unavailable.");}
    }
}
