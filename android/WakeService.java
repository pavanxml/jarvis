package com.pavanxml.jarvisvoice;

import android.app.*;
import android.content.*;
import android.content.pm.*;
import android.os.*;
import android.media.*;
import android.Manifest;
import android.speech.tts.TextToSpeech;
import java.util.*;
import java.text.DateFormat;

// Optional, explicitly started from the visible activity. Never starts itself at boot.
public final class WakeService extends Service {
    static final String CHANNEL="jarvis-listening";
    static final int NOTE=81, RESULT=82, RESPONSE=83;
    static final String STOP="com.pavanxml.jarvisvoice.STOP";
    private static final int FLAGS=PendingIntent.FLAG_IMMUTABLE|PendingIntent.FLAG_UPDATE_CURRENT;
    private static WakeService active;
    private static boolean foreground,keyboard,review;
    static void reviewing(boolean visible){
        review=visible;if(active!=null)active.sync();
    }
    private static volatile boolean requested;
    private final Handler handler=new Handler(Looper.getMainLooper());
    private final AssistantEngine assistant=new AssistantEngine();
    private int session;
    static boolean readyForGesture(){
        return active!=null&&active.available()&&!CallControl.talking(active);
    }
    private Wake wake;
    private Voice voice;
    private TextToSpeech tts;
    private boolean canSpeak,registered;
    private NotificationManager manager;
    private final BroadcastReceiver screen=new BroadcastReceiver(){
        @Override public void onReceive(Context context, Intent intent){sync();}
    };
    static boolean enabled(){return requested;}
    static void request(Context context){
        if(requested)return;
        requested=true;
        try{context.startForegroundService(new Intent(context,WakeService.class));}
        catch(RuntimeException ex){requested=false;MainActivity.backgroundStopped("Couldn’t start the listening notification.");}
    }
    static void stopRequested(){
        requested=false;if(active!=null)active.stopNow();
    }
    static void activityVisible(boolean visible){
        foreground=visible;if(active!=null)active.sync();
    }
    static void keyboardVisible(boolean visible){
        if(visible==keyboard)return;
        keyboard=visible;if(active!=null)active.sync();
    }
    static boolean notificationsAllowed(Context c){
        NotificationManager nm=c.getSystemService(NotificationManager.class);
        NotificationChannel ch=nm.getNotificationChannel(CHANNEL);
        return nm.areNotificationsEnabled()&&(ch==null||ch.getImportance()!=NotificationManager.IMPORTANCE_NONE);
    }
    private boolean locked(){
        return !getSystemService(PowerManager.class).isInteractive()||getSystemService(KeyguardManager.class).isKeyguardLocked();
    }
    private boolean permitted(){
        return notificationsAllowed(this)&&checkSelfPermission(Manifest.permission.RECORD_AUDIO)==PackageManager.PERMISSION_GRANTED;
    }
    private boolean available(){return active==this&&requested&&!foreground&&!review&&!keyboard&&!locked()&&permitted();}
    private final Runnable watchCall=new Runnable(){
        public void run(){
            if(!available())return;
            if(CallControl.talking(WakeService.this)){sync();return;}
            handler.postDelayed(this,1400);
        }
    };
    private PendingIntent home(){
        return PendingIntent.getActivity(this,1,new Intent(this,MainActivity.class).addFlags(Intent.FLAG_ACTIVITY_SINGLE_TOP|Intent.FLAG_ACTIVITY_CLEAR_TOP),FLAGS);
    }
    private Notification note(String message){
        PendingIntent stop=PendingIntent.getService(this,2,new Intent(this,WakeService.class).setAction(STOP),FLAGS);
        return new Notification.Builder(this,CHANNEL).setSmallIcon(android.R.drawable.ic_btn_speak_now)
            .setContentTitle("JARVIS · Hey Jarvis enabled").setContentText(message)
            .setOnlyAlertOnce(true).setOngoing(true).setContentIntent(home())
            .setDeleteIntent(stop).setVisibility(Notification.VISIBILITY_PRIVATE)
            .addAction(new Notification.Action.Builder((android.graphics.drawable.Icon)null,"Stop",stop).build()).build();
    }
    private void status(String message){if(active==this&&requested)manager.notify(NOTE,note(message));}
    private void stopNow(){
        requested=false;assistant.clear();session++;
        handler.removeCallbacksAndMessages(null);
        wake.stop();voice.stop();
        if(tts!=null)tts.stop();
        manager.cancel(RESULT);manager.cancel(RESPONSE);stopForeground(STOP_FOREGROUND_REMOVE);stopSelf();
    }
    private void fail(String reason){
        stopNow();MainActivity.backgroundStopped(reason);
    }
    @Override public void onCreate(){
        super.onCreate();
        manager=getSystemService(NotificationManager.class);
        wake=new Wake(this);voice=new Voice(this);
        NotificationChannel channel=new NotificationChannel(CHANNEL,"Hey Jarvis microphone",NotificationManager.IMPORTANCE_DEFAULT);
        channel.setSound(null,null);channel.enableVibration(false);manager.createNotificationChannel(channel);
    }
    @Override public int onStartCommand(Intent i,int flags,int id){
        if(i==null||STOP.equals(i.getAction())||!requested){fail("");return START_NOT_STICKY;}
        active=this;
        if(!permitted()){fail("Enable microphone and notification permissions to listen in the background.");return START_NOT_STICKY;}
        try{
            if(Build.VERSION.SDK_INT>=30)startForeground(NOTE,note("Starting…"),ServiceInfo.FOREGROUND_SERVICE_TYPE_MICROPHONE);
            else startForeground(NOTE,note("Starting…"));
        }catch(RuntimeException e){fail("Android couldn’t start microphone access.");return START_NOT_STICKY;}
        if(!registered){
            IntentFilter f=new IntentFilter(Intent.ACTION_SCREEN_OFF);f.addAction(Intent.ACTION_USER_PRESENT);f.addAction(Intent.ACTION_SCREEN_ON);
            if(Build.VERSION.SDK_INT>=33)registerReceiver(screen,f,Context.RECEIVER_NOT_EXPORTED);
            else registerReceiver(screen,f);
            registered=true;
            tts=new TextToSpeech(this,s->canSpeak=s==TextToSpeech.SUCCESS);
        }
        sync();return START_NOT_STICKY;
    }
    private void sync(){
        session++;assistant.cancel();
        if(locked()||foreground||CallControl.talking(this))assistant.clear();
        handler.removeCallbacksAndMessages(null);wake.stop();voice.stop();if(tts!=null)tts.stop();
        if(!requested)return;
        if(!permitted()){fail("Listening stopped. Check microphone and notification permissions.");return;}
        if(locked()){manager.cancel(RESULT);manager.cancel(RESPONSE);status("Paused while locked");return;}
        if(foreground||review||keyboard){status(keyboard?"Paused while the voice keyboard is visible":"In JARVIS · ready when you switch apps");return;}
        if(CallControl.talking(this)){
            status("Paused during your call");handler.postDelayed(this::sync,2000);return;
        }
        handler.postDelayed(watchCall,1400);
        status("Starting offline wake detection…");
        handler.postDelayed(()->{
            if(!available())return;
            wake.startCommands(()->status("Microphone on · say Hey Jarvis"),cmd->{
                if(!available())return;
                if(cmd.isEmpty())heard();else command(cmd);
            },()->{if(CallControl.talking(this))sync();else fail("The wake listener stopped. Check your microphone.");});
        },240);
    }
    private void heard(){
        if(!available())return;
        status("Listening for a command…");
        try{
            ToneGenerator tone=new ToneGenerator(AudioManager.STREAM_MUSIC,38);
            tone.startTone(ToneGenerator.TONE_PROP_BEEP,110);
            handler.postDelayed(tone::release,220);
        }catch(RuntimeException ignored){}
        handler.postDelayed(()->{
            if(!available())return;
            String language=getSharedPreferences("voice",MODE_PRIVATE).getString("lang","en-IN");
            voice.start(language,(error,text)->{
                if(!available())return;
                if(!error.isEmpty()){status("No command heard. Try again.");handler.postDelayed(this::sync,1600);return;}
                command(text);
            });
        },250);
    }
    private void resumeAfterSpeech(){
        if(!available())return;
        if(tts!=null&&tts.isSpeaking())handler.postDelayed(this::resumeAfterSpeech,350);
        else sync();
    }
    private void reply(String text){
        if(!available()||CallControl.talking(this))return;
        status("Reply ready");
        if(canSpeak&&getSharedPreferences("voice",MODE_PRIVATE).getBoolean("sound",true)){
            tts.setLanguage(Locale.forLanguageTag(getSharedPreferences("voice",MODE_PRIVATE).getString("lang","en-IN")));
            tts.speak(text,TextToSpeech.QUEUE_FLUSH,null,"reply");
        }else{
            manager.notify(RESPONSE,new Notification.Builder(this,CHANNEL).setSmallIcon(android.R.drawable.ic_btn_speak_now)
                .setContentTitle("JARVIS").setContentText(text).setStyle(new Notification.BigTextStyle().bigText(text))
                .setVisibility(Notification.VISIBILITY_SECRET).setTimeoutAfter(30000).setAutoCancel(true).build());
        }
        handler.postDelayed(this::resumeAfterSpeech,450);
    }
    private void command(String text){
        if(!available()||CallControl.talking(this))return;
        if(SpokenName.answer(text)){
            handler.removeCallbacksAndMessages(null);wake.stop();voice.stop();
            String error=CallControl.answer(this);
            status(error.isEmpty()?"Check your call screen":error);
            handler.postDelayed(this::sync,2600);return;
        }
        if(PhoneRequest.parse(text)!=null){
            // User action opens the private review activity. Never dial from a service.
            Intent reviewIntent=PhoneActivity.review(this,text).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK);
            PendingIntent pending=PendingIntent.getActivity(this,4,reviewIntent,
                PendingIntent.FLAG_CANCEL_CURRENT|PendingIntent.FLAG_ONE_SHOT|PendingIntent.FLAG_IMMUTABLE);
            manager.notify(RESULT,new Notification.Builder(this,CHANNEL).setSmallIcon(android.R.drawable.ic_btn_speak_now)
                .setContentTitle("JARVIS · Review request").setContentText("Tap to check the recipient")
                .setVisibility(Notification.VISIBILITY_PRIVATE).setContentIntent(pending)
                .setTimeoutAfter(35000L).setAutoCancel(true).build());
            reply("Check the notification to review the recipient.");return;
        }
        DeviceRequest device=DeviceRequest.parse(text);
        if(device!=null){
            try{
                if(device.kind.equals("reelNext")||device.kind.equals("reelPrevious")){
                    int token=session;
                    ReelService.move(device.kind.equals("reelNext"),message->{if(token==session)reply(message);});
                    return;
                }
                Intent action=DeviceTools.external(this,device);
                if(action!=null){
                    action.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK);
                    PendingIntent open=PendingIntent.getActivity(this,5,action,PendingIntent.FLAG_CANCEL_CURRENT|PendingIntent.FLAG_IMMUTABLE|PendingIntent.FLAG_ONE_SHOT);
                    manager.notify(RESULT,new Notification.Builder(this,CHANNEL).setSmallIcon(android.R.drawable.ic_btn_speak_now)
                        .setContentTitle("JARVIS · "+device.kind).setContentText("Tap to continue")
                        .setTimeoutAfter(35000L).setVisibility(Notification.VISIBILITY_PRIVATE)
                        .setAutoCancel(true).setContentIntent(open).build());
                    reply("Tap the Jarvis notification to continue.");
                }else{
                    status("Working on your request…");
                    assistant.run(this,device,this::reply);
                }
            }catch(RuntimeException e){reply(device.kind.equals("homeDashboard")?"Set up the Home Assistant app first.":"This action is unavailable.");}
            return;
        }
        String target=SpokenName.clean(text);
        if(target.equals("stop")||target.equals("stoplistening")||target.equals("turnoff")){fail("");return;}
        if(SpokenName.time(target)||SpokenName.date(target)){
            String msg=(SpokenName.time(target)?DateFormat.getTimeInstance(DateFormat.SHORT):DateFormat.getDateInstance(DateFormat.FULL)).format(new Date());
            reply(msg);return;
        }
        if(text.matches("(?i)(?:show|open) (?:my |the )?dashboard[.!?]?")){
            reply(DeviceTools.apply(this,new DeviceRequest("briefing")));return;
        }
        PackageManager pm=getPackageManager();
        Intent found=null;
        String title="Open JARVIS to choose an app";
        for(ResolveInfo item:pm.queryIntentActivities(new Intent(Intent.ACTION_MAIN).addCategory(Intent.CATEGORY_LAUNCHER),0)){
            ActivityInfo a=item.activityInfo;
            if(!a.exported||!a.enabled||getPackageName().equals(a.packageName))continue;
            String label=item.loadLabel(pm).toString().trim();
            if(!target.isEmpty()&&SpokenName.key(label).equals(target)){
                if(found!=null){found=null;title="Choose between matching apps in JARVIS";break;}
                found=Intent.makeMainActivity(new ComponentName(a.packageName,a.name))
                    .addFlags(Intent.FLAG_ACTIVITY_NEW_TASK|Intent.FLAG_ACTIVITY_RESET_TASK_IF_NEEDED);
                title="Open "+label;
            }
        }
        PendingIntent launch=found==null?home():PendingIntent.getActivity(this,3,found,FLAGS);
        if(!available())return;
        manager.notify(RESULT,new Notification.Builder(this,CHANNEL).setSmallIcon(android.R.drawable.ic_btn_speak_now)
            .setContentTitle(title).setContentText("Tap to continue").setContentIntent(launch)
            .setTimeoutAfter(45000L).setAutoCancel(true).setVisibility(Notification.VISIBILITY_PRIVATE).build());
        reply(found==null?"I couldn’t match that. Try another command or check the Jarvis guide.":"Tap the notification to open the app.");
    }
    @Override public IBinder onBind(Intent i){return null;}
    @Override public void onDestroy(){
        requested=false;active=null;session++;assistant.clear();
        if(registered)unregisterReceiver(screen);
        handler.removeCallbacksAndMessages(null);wake.stop();voice.stop();manager.cancel(RESULT);manager.cancel(RESPONSE);
        if(tts!=null)tts.shutdown();
        super.onDestroy();
    }
}
