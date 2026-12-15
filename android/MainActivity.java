package com.pavanxml.jarvisvoice;

import android.app.Activity;
import android.content.*;
import android.content.pm.*;
import android.graphics.Color;
import android.net.Uri;
import android.os.*;
import android.provider.Settings;
import android.speech.tts.*;
import android.webkit.*;
import android.view.*;
import android.view.inputmethod.InputMethodManager;
import android.widget.FrameLayout;
import android.Manifest;
import java.io.*;
import java.util.*;
import org.json.*;

public final class MainActivity extends Activity {
    private static java.lang.ref.WeakReference<MainActivity> current=new java.lang.ref.WeakReference<>(null);
    static void backgroundStopped(String reason){
        MainActivity m=current.get();
        if(m!=null)m.js("window.jarvisStopped?.("+JSONObject.quote(reason)+")");
    }
    private static final String HOME="https://appassets.androidplatform.net/";
    private WebView web;
    private Voice voice;
    private Wake wake;
    private boolean lite(){return "com.pavanxml.jarvisvoice.lite".equals(getPackageName());}
    private TextToSpeech tts;
    private final AssistantEngine assistant=new AssistantEngine();
    private boolean ready;
    private volatile boolean visible;
    private boolean inCall;
    private final Handler monitor=new Handler(Looper.getMainLooper());
    private final Runnable checkCalls=new Runnable(){
        @Override public void run(){
            if(!visible)return;
            boolean busy=CallControl.talking(MainActivity.this);
            if(inCall!=busy){
                inCall=busy;
                if(busy){assistant.clear();if(wake!=null)wake.stop();voice.stop();if(tts!=null)tts.stop();}
                js("window.jarvisInCall?.("+busy+")");
            }
            monitor.postDelayed(this,1200);
        }
    };
    private Runnable pending,denied;
    private final Map<String,ComponentName> components=new java.util.concurrent.ConcurrentHashMap<>();

    public void onCreate(Bundle saved){
        super.onCreate(saved);
        Gemini.initialize(this);
        current=new java.lang.ref.WeakReference<>(this);
        voice=new Voice(this);
        if(!lite())wake=new Wake(this);
        FrameLayout root=new FrameLayout(this);
        root.setBackgroundColor(Color.rgb(8,12,21));
        if(Build.VERSION.SDK_INT>=30){
            getWindow().setDecorFitsSystemWindows(false);
            root.setOnApplyWindowInsetsListener((view,insets)->{
                android.graphics.Insets bars=insets.getInsets(WindowInsets.Type.systemBars()|WindowInsets.Type.displayCutout()|WindowInsets.Type.ime());
                view.setPadding(bars.left,bars.top,bars.right,bars.bottom);return WindowInsets.CONSUMED;
            });
        }
        web=new WebView(this);
        web.setBackgroundColor(Color.rgb(8,12,21));
        WebSettings config=web.getSettings();
        config.setJavaScriptEnabled(true);config.setDomStorageEnabled(true);
        config.setAllowFileAccess(false);config.setAllowContentAccess(false);
        config.setMixedContentMode(WebSettings.MIXED_CONTENT_NEVER_ALLOW);
        if(Build.VERSION.SDK_INT>=26)web.setImportantForAutofill(View.IMPORTANT_FOR_AUTOFILL_NO_EXCLUDE_DESCENDANTS);
        web.setWebViewClient(new WebViewClient(){
            @Override public boolean shouldOverrideUrlLoading(WebView w, WebResourceRequest r){
                if(r.isForMainFrame()&&r.hasGesture())visitExternal(r.getUrl().toString());
                return true;
            }
            @Override public WebResourceResponse shouldInterceptRequest(WebView w,WebResourceRequest req){
                String resource=req.getUrl().toString();
                if(resource.startsWith(HOME)){
                    String name=resource.substring(HOME.length());
                    if(name.matches("[A-Za-z0-9-]+\\.(html|js|css|png|woff2|webmanifest)")){
                        try{
                            String mime=name.endsWith(".js")?"text/javascript":name.endsWith(".css")?"text/css":name.endsWith(".png")?"image/png":name.endsWith(".woff2")?"font/woff2":name.endsWith(".webmanifest")?"application/manifest+json":"text/html";
                            Map<String,String> headers=new HashMap<>();
                            headers.put("Content-Security-Policy","default-src 'self'; object-src 'none'; frame-src 'none'; base-uri 'none'; form-action 'none'");
                            return new WebResourceResponse(mime,"UTF-8",200,"OK",headers,getAssets().open(name));
                        }catch(IOException ignored){}
                    }
                }
                return new WebResourceResponse("text/plain","UTF-8",404,"Missing",null,new ByteArrayInputStream(new byte[0]));
            }
        });
        web.addJavascriptInterface(new Bridge(),"JarvisAndroid");
        root.addView(web);setContentView(root);
        web.loadUrl(HOME+"index.html");
        tts=new TextToSpeech(this,status->ready=status==TextToSpeech.SUCCESS);
        tts.setOnUtteranceProgressListener(new UtteranceProgressListener(){
            public void onStart(String id){}
            public void onDone(String id){js("window.jarvisSpoken("+Integer.parseInt(id)+")");}
            public void onError(String id){onDone(id);}
        });
        if(Build.VERSION.SDK_INT>=33)getOnBackInvokedDispatcher().registerOnBackInvokedCallback(0,()->onBackPressed());
    }
    private void js(String script){runOnUiThread(()->{if(web!=null)web.evaluateJavascript(script,null);});}
    private void problem(){js("window.jarvisUnavailable()");}
    private void visitExternal(String url){
        try{
            Uri u=Uri.parse(url);
            if(!visible||!"https".equals(u.getScheme())||u.getHost()==null||u.getUserInfo()!=null)return;
            startActivity(new Intent(Intent.ACTION_VIEW,u).addCategory(Intent.CATEGORY_BROWSABLE));
        }catch(RuntimeException e){problem();}
    }
    private void permission(Runnable action,Runnable failure){
        if(!visible||pending!=null){failure.run();return;}
        if(checkSelfPermission(Manifest.permission.RECORD_AUDIO)==PackageManager.PERMISSION_GRANTED){action.run();return;}
        pending=action;denied=failure;
        requestPermissions(new String[]{Manifest.permission.RECORD_AUDIO},91);
    }
    @Override public void onRequestPermissionsResult(int code,String[] perms,int[] grants){
        super.onRequestPermissionsResult(code,perms,grants);
        if(code==93){
            boolean ok=CallControl.granted(this,Manifest.permission.READ_PHONE_STATE)&&CallControl.granted(this,Manifest.permission.ANSWER_PHONE_CALLS);
            setAnswering(ok);return;
        }
        if(code==92){
            if(visible&&grants.length>0&&grants[0]==PackageManager.PERMISSION_GRANTED)startBackground();
            else backgroundStopped("Allow notifications to see the listening indicator and Stop button.");
            return;
        }
        if(code!=91||pending==null)return;
        Runnable task=grants.length>0&&grants[0]==PackageManager.PERMISSION_GRANTED?pending:denied;
        pending=null;denied=null;
        if(visible)task.run();
    }
    private void startBackground(){
        if(!visible)return;
        if(Build.VERSION.SDK_INT>=33&&checkSelfPermission(Manifest.permission.POST_NOTIFICATIONS)!=PackageManager.PERMISSION_GRANTED){
            requestPermissions(new String[]{Manifest.permission.POST_NOTIFICATIONS},92);return;
        }
        if(!WakeService.notificationsAllowed(this)){backgroundStopped("Enable JARVIS notifications first.");return;}
        WakeService.request(this);
        if(WakeService.enabled())js("window.jarvisBackgroundStarted?.()");
    }
    private void send(int id,String error,String text){
        js("window.jarvisVoice("+id+","+JSONObject.quote(error)+","+JSONObject.quote(text)+")");
    }
    private void setAnswering(boolean enabled){
        getSharedPreferences("voice",MODE_PRIVATE).edit().putBoolean("answer",enabled).apply();
        js("window.jarvisAnswerChanged?.("+enabled+")");
    }
    public final class Bridge {
        @JavascriptInterface public boolean isLite(){return lite();}
        @JavascriptInterface public boolean reelControlsEnabled(){return ReelService.enabled();}
        @JavascriptInterface public void openReelSettings(){
            if(lite())return;
            runOnUiThread(()->{
                if(!visible||!CallControl.unlocked(MainActivity.this))return;
                try{startActivity(new Intent(Settings.ACTION_ACCESSIBILITY_SETTINGS));}
                catch(ActivityNotFoundException ex){problem();}
            });
        }
        @JavascriptInterface public String dashboard(){
            if(!visible||!CallControl.unlocked(MainActivity.this))return "{}";
            try{
                int count=getSharedPreferences("lists",MODE_PRIVATE).getStringSet("shopping",Collections.emptySet()).size();
                return new JSONObject().put("battery",DeviceTools.apply(MainActivity.this,new DeviceRequest("battery")))
                    .put("count",count).put("connected",HomeControl.paired(MainActivity.this)).toString();
            }catch(Exception ex){return "{}";}
        }
        @JavascriptInterface public boolean personalGemini(){return Gemini.personal();}
        @JavascriptInterface public boolean geminiEnabled(){return Gemini.enabled();}
        @JavascriptInterface public void configureGemini(){
            runOnUiThread(()->{
                if(visible&&CallControl.unlocked(MainActivity.this))Gemini.setup(MainActivity.this,()->{
                    assistant.clear();js("window.jarvisGeminiChanged?.()");
                });
            });
        }
        @JavascriptInterface public boolean onlineAnswers(){return AssistantEngine.online(MainActivity.this);}
        @JavascriptInterface public void allowLookups(boolean on){
            if(!visible||!CallControl.unlocked(MainActivity.this))return;
            getSharedPreferences("voice",MODE_PRIVATE).edit().putBoolean("lookups",on).apply();
            runOnUiThread(assistant::clear);
        }
        @JavascriptInterface public void configureHome(){
            runOnUiThread(()->{
                if(visible&&CallControl.unlocked(MainActivity.this))HomeControl.setup(MainActivity.this);
            });
        }
        @JavascriptInterface public void cancelReply(){runOnUiThread(assistant::cancel);}
        @JavascriptInterface public boolean answering(){return CallControl.enabled(MainActivity.this);}
        @JavascriptInterface public void setAnswer(boolean enable){
            if(lite())return;
            runOnUiThread(()->{
                if(!visible||!CallControl.unlocked(MainActivity.this))return;
                if(!enable){setAnswering(false);return;}
                requestPermissions(new String[]{Manifest.permission.READ_PHONE_STATE,Manifest.permission.ANSWER_PHONE_CALLS},93);
            });
        }
        @JavascriptInterface public boolean phoneCommand(String raw){
            if(raw==null||raw.length()>1700)return false;
            boolean answering=SpokenName.answer(raw);
            if(!answering&&PhoneRequest.parse(raw)==null)return false;
            if(lite()){phoneStatus("Use the full JARVIS app for phone and contact commands.");return true;}
            runOnUiThread(()->{
                if(!visible||!CallControl.unlocked(MainActivity.this))return;
                voice.stop();if(wake!=null)wake.stop();tts.stop();
                if(answering){
                    String error=CallControl.answer(MainActivity.this);
                    if(!error.isEmpty()){phoneStatus(error);return;}
                    js("window.jarvisInCall?.(true)");
                    inCall=true;
                    monitor.removeCallbacks(checkCalls);
                    monitor.postDelayed(()->{
                        if(!visible)return;
                        if(!CallControl.talking(MainActivity.this)){
                            inCall=false;js("window.jarvisInCall?.(false)");
                            phoneStatus("Check your phone’s call screen.");
                        }
                        checkCalls.run();
                    },2400);
                    return;
                }
                try{startActivity(PhoneActivity.review(MainActivity.this,raw));}
                catch(RuntimeException e){phoneStatus("Couldn’t open phone controls.");}
            });
            return true;
        }
        private void phoneStatus(String msg){js("window.jarvisPhoneStatus?.("+JSONObject.quote(msg)+")");}
        @JavascriptInterface public boolean deviceCommand(String text){
            DeviceRequest r=DeviceRequest.parse(text);
            if(r==null)return false;
            if(lite()&&r.kind.startsWith("reel")){phoneStatus("Use the full JARVIS app to control reels.");return true;}
            runOnUiThread(()->{
                if(!visible||!CallControl.unlocked(MainActivity.this)||CallControl.talking(MainActivity.this))return;
                try{
                    Intent target=DeviceTools.external(MainActivity.this,r);
                    if(target==null)assistant.run(MainActivity.this,r,answer->{
                        if(visible&&!inCall&&CallControl.unlocked(MainActivity.this))phoneStatus(answer);
                    });
                    else startActivity(target);
                }catch(RuntimeException e){phoneStatus(r.kind.equals("homeDashboard")?"Open the Home Assistant app after installing and pairing it.":"This action isn’t available here.");}
            });
            return true;
        }
        @JavascriptInterface public void chime(){
            runOnUiThread(()->{
                if(!visible)return;
                try{
                    android.media.ToneGenerator beep=new android.media.ToneGenerator(android.media.AudioManager.STREAM_MUSIC,38);
                    beep.startTone(android.media.ToneGenerator.TONE_PROP_BEEP,110);
                    new Handler(Looper.getMainLooper()).postDelayed(beep::release,220);
                }catch(RuntimeException ignored){}
            });
        }
        @JavascriptInterface public void enableBackground(){
            if(lite())return;
            runOnUiThread(()->permission(MainActivity.this::startBackground,()->backgroundStopped("Allow microphone access to use Hey Jarvis.")));
        }
        @JavascriptInterface public void endBackground(){runOnUiThread(WakeService::stopRequested);}
        @JavascriptInterface public boolean backgroundEnabled(){return WakeService.enabled();}
        @JavascriptInterface public void preferences(String lang,boolean sound){
            getSharedPreferences("voice",MODE_PRIVATE).edit().putString("lang",lang).putBoolean("sound",sound).apply();
        }
        @JavascriptInterface public String launchers(){
            JSONArray array=new JSONArray();
            PackageManager pm=getPackageManager();
            List<ResolveInfo> list=pm.queryIntentActivities(new Intent(Intent.ACTION_MAIN).addCategory(Intent.CATEGORY_LAUNCHER),0);
            list.sort(new ResolveInfo.DisplayNameComparator(pm));
            components.clear();
            for(ResolveInfo info:list){
                ActivityInfo a=info.activityInfo;
                if(!a.exported||!a.enabled||a.packageName.equals(getPackageName()))continue;
                ComponentName c=new ComponentName(a.packageName,a.name);
                String id=c.flattenToString();
                try{
                    String title=info.loadLabel(pm).toString().trim();
                    if(title.isEmpty())continue;
                    components.put(id,c);
                    array.put(new JSONObject().put("id",id).put("name",title));
                }catch(Exception ignored){}
            }
            return array.toString();
        }
        @JavascriptInterface public void launch(String id){
            runOnUiThread(()->{
                if(!visible)return;
                ComponentName component=components.get(id);
                if(component==null){problem();return;}
                try{startActivity(Intent.makeMainActivity(component).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK|Intent.FLAG_ACTIVITY_RESET_TASK_IF_NEEDED));}
                catch(RuntimeException e){problem();}
            });
        }
        @JavascriptInterface public void visit(String url){runOnUiThread(()->visitExternal(url));}
        @JavascriptInterface public void copy(String text){
            runOnUiThread(()->{if(visible)getSystemService(ClipboardManager.class).setPrimaryClip(ClipData.newPlainText("Draft",text));});
        }
        @JavascriptInterface public void keyboards(){if(lite())return;runOnUiThread(()->{
            if(!visible)return;
            try{startActivity(new Intent(Settings.ACTION_INPUT_METHOD_SETTINGS));}catch(ActivityNotFoundException e){problem();}
        });}
        @JavascriptInterface public void pick(){if(lite())return;runOnUiThread(()->{if(visible)getSystemService(InputMethodManager.class).showInputMethodPicker();});}
        @JavascriptInterface public void leave(){runOnUiThread(()->moveTaskToBack(true));}
        @JavascriptInterface public void listen(int id,String lang){
            runOnUiThread(()->permission(()->{
                if(CallControl.talking(MainActivity.this)){js("window.jarvisInCall?.(true)");inCall=true;return;}
                if(wake!=null)wake.stop();
                voice.start(lang,(err,text)->send(id,err,text));
            },()->send(id,"not-allowed","")));
        }
        @JavascriptInterface public void cancelListen(){runOnUiThread(()->{pending=null;denied=null;voice.stop();});}
        @JavascriptInterface public void waitForHey(int token){
            if(lite()){js("jarvisWake("+token+",'error')");return;}
            runOnUiThread(()->permission(()->{
                if(CallControl.talking(MainActivity.this)){js("window.jarvisInCall?.(true)");inCall=true;return;}
                voice.stop();
                wake.startCommands(()->js("jarvisWake("+token+",'ready')"),cmd->js("jarvisWake("+token+",'heard',"+JSONObject.quote(cmd)+")"),()->js("jarvisWake("+token+",'error')"));
            },()->js("jarvisWake("+token+",'denied')")));
        }
        @JavascriptInterface public void stopWaiting(){runOnUiThread(()->{pending=null;denied=null;if(wake!=null)wake.stop();});}
        @JavascriptInterface public void enableKeyboardVoice(){
            if(lite())return;
            runOnUiThread(()->permission(()->js("window.micInfo(true)"),()->js("window.micInfo(false)")));
        }
        @JavascriptInterface public void speak(int id,String text,String lang){
            runOnUiThread(()->{
                if(visible&&ready&&tts.setLanguage(Locale.forLanguageTag(lang))>=0&&
                    tts.speak(text,TextToSpeech.QUEUE_FLUSH,null,""+id)==TextToSpeech.SUCCESS)return;
                js("window.jarvisSpoken("+id+")");
            });
        }
        @JavascriptInterface public void silence(){runOnUiThread(()->tts.stop());}
    }
    @Override public void onStart(){
        super.onStart();visible=true;WakeService.activityVisible(true);
        monitor.removeCallbacksAndMessages(null);checkCalls.run();js("window.jarvisResume?.()");
    }
    @Override public void onStop(){
        monitor.removeCallbacksAndMessages(null);
        visible=false;assistant.clear();if(wake!=null)wake.stop();voice.stop();tts.stop();pending=null;denied=null;
        js("window.jarvisPause?.()");WakeService.activityVisible(false);super.onStop();
    }
    @Override public void onBackPressed(){js("window.jarvisBack ? window.jarvisBack() : JarvisAndroid.leave()");}
    @Override public void onDestroy(){
        if(wake!=null)wake.stop();voice.stop();tts.shutdown();web.removeJavascriptInterface("JarvisAndroid");web.destroy();web=null;super.onDestroy();
    }
}
