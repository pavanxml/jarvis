package com.pavanxml.jarvisvoice;

import android.Manifest;
import android.app.Activity;
import android.content.*;
import android.content.pm.PackageManager;
import android.database.Cursor;
import android.graphics.*;
import android.graphics.drawable.GradientDrawable;
import android.net.Uri;
import android.os.*;
import android.provider.ContactsContract.CommonDataKinds.Phone;
import android.speech.tts.*;
import android.telephony.*;
import android.view.*;
import android.widget.*;
import java.util.*;
import java.util.concurrent.*;
import java.util.function.Consumer;
import static com.pavanxml.jarvisvoice.PhoneRequest.Kind;

// Only this private, foreground screen can resolve contacts or place a call.
public final class PhoneActivity extends Activity {
    private static final int CONTACTS=51,CALL=52;
    private final ExecutorService worker=Executors.newSingleThreadExecutor();
    private final Handler ui=new Handler(Looper.getMainLooper());
    private PhoneRequest request;
    private PhoneRequest.Entry selected;
    private LinearLayout card;
    private TextView hint;
    private Voice voice;
    private TextToSpeech speech;
    private boolean ready,started,waiting,used;
    private String pendingSpeech,language;
    private long expires;
    private int generation;
    private Consumer<String> response;
    static Intent review(Context c,String raw){
        return new Intent(c,PhoneActivity.class).putExtra("request",raw);
    }
    private int dp(int value){return Math.round(getResources().getDisplayMetrics().density*value);}
    private boolean active(){return started&&!isFinishing()&&!used&&CallControl.unlocked(this);}
    private GradientDrawable round(int color,int radius){
        GradientDrawable bg=new GradientDrawable();bg.setColor(color);bg.setCornerRadius(dp(radius));return bg;
    }
    private TextView label(String text,int size,int color){
        TextView v=new TextView(this);v.setText(text);v.setTextSize(size);v.setTextColor(color);v.setGravity(Gravity.CENTER);
        v.setPadding(dp(8),dp(6),dp(8),dp(7));card.addView(v,new LinearLayout.LayoutParams(-1,-2));return v;
    }
    private void button(String caption,boolean primary,Runnable action){
        Button b=new Button(this);b.setText(caption);b.setAllCaps(false);b.setTextSize(16);b.setTextColor(Color.WHITE);
        b.setBackground(round(primary?0xff315ee0:0xff1c2a43,18));b.setMinHeight(dp(54));b.setPadding(dp(16),dp(11),dp(16),dp(11));
        b.setOnClickListener(v->{if(active())action.run();});
        LinearLayout.LayoutParams p=new LinearLayout.LayoutParams(-1,-2);p.topMargin=dp(12);card.addView(b,p);
    }
    private void stopPrompt(){
        generation++;response=null;pendingSpeech=null;voice.stop();if(speech!=null)speech.stop();
    }
    private void heading(String title){
        stopPrompt();card.removeAllViews();
        TextView brand=label("J A R V I S",13,0xff88bcff);brand.setLetterSpacing(.12f);
        label(title,28,Color.WHITE).setTypeface(Typeface.DEFAULT_BOLD);
        hint=label("",15,0xffbed1ea);
    }
    private void error(String message){
        heading(message);hint.setVisibility(View.GONE);button("Back to JARVIS",true,this::finish);
    }
    private void prompt(String text,Consumer<String> then){
        if(!getSharedPreferences("voice",MODE_PRIVATE).getBoolean("sound",true))return;
        response=then;pendingSpeech=text;
        if(ready)speak();
    }
    private void speak(){
        if(!active()||pendingSpeech==null)return;
        String line=pendingSpeech;pendingSpeech=null;
        if(speech.setLanguage(Locale.forLanguageTag(language))<0)speech.setLanguage(Locale.US);
        speech.speak(line,TextToSpeech.QUEUE_FLUSH,null,String.valueOf(generation));
    }
    private void listen(int key){
        if(!active()||key!=generation||response==null||!hasWindowFocus()||
           !CallControl.granted(this,Manifest.permission.RECORD_AUDIO)||CallControl.talking(this))return;
        if(selected==null)hint.setText("Listening…");
        voice.start(language,(err,heard)->{
            if(!active()||key!=generation||response==null||!hasWindowFocus())return;
            Consumer<String> cb=response;response=null;
            if(!err.isEmpty()){if(selected==null)hint.setText("Use the buttons below.");return;}
            cb.accept(heard);
        });
    }
    @Override protected void onCreate(Bundle state){
        super.onCreate(state);
        getWindow().addFlags(WindowManager.LayoutParams.FLAG_SECURE);
        request=PhoneRequest.parse(getIntent().getStringExtra("request"));
        voice=new Voice(this);
        if(request==null||state!=null||!CallControl.unlocked(this)){finish();return;}
        language=getSharedPreferences("voice",MODE_PRIVATE).getString("lang","en-IN");
        ScrollView scroller=new ScrollView(this);scroller.setFillViewport(true);
        scroller.setBackground(new GradientDrawable(GradientDrawable.Orientation.TOP_BOTTOM,new int[]{0xff102449,0xff080e1c,0xff060a13}));
        LinearLayout container=new LinearLayout(this);container.setGravity(Gravity.CENTER);container.setOrientation(LinearLayout.VERTICAL);
        container.setPadding(dp(20),dp(52),dp(20),dp(46));card=new LinearLayout(this);card.setOrientation(LinearLayout.VERTICAL);
        card.setPadding(dp(18),dp(21),dp(18),dp(18));GradientDrawable bg=round(0xff101a2e,26);bg.setStroke(dp(1),0xff2b3f5d);card.setBackground(bg);
        container.addView(card,new LinearLayout.LayoutParams(Math.min(dp(420),getResources().getDisplayMetrics().widthPixels-dp(40)),-2));
        scroller.addView(container);setContentView(scroller);
        speech=new TextToSpeech(this,code->ui.post(()->{ready=code==TextToSpeech.SUCCESS;if(ready)speak();}));
        speech.setOnUtteranceProgressListener(new UtteranceProgressListener(){
            public void onStart(String id){}
            public void onError(String id){}
            public void onDone(String id){ui.postDelayed(()->listen(Integer.parseInt(id)),320);}
        });
        heading("Checking…");
    }
    @Override protected void onStart(){
        super.onStart();started=true;WakeService.reviewing(true);
        if(request==null||isFinishing())return;
        if(CallControl.talking(this)){error("A call is already active");return;}
        String direct=PhoneRequest.spokenNumber(request.target);
        if(!direct.isEmpty()){choose(new PhoneRequest.Entry("Phone number",direct,""));return;}
        if(!request.validName()){error("Use a name or a full phone number");return;}
        if(CallControl.granted(this,Manifest.permission.READ_CONTACTS))lookup();
        else{waiting=true;requestPermissions(new String[]{Manifest.permission.READ_CONTACTS},CONTACTS);}
    }
    @Override public void onRequestPermissionsResult(int code,String[] permissions,int[] result){
        super.onRequestPermissionsResult(code,permissions,result);
        if(!waiting||!active())return;
        waiting=false;
        boolean ok=result.length>0&&result[0]==PackageManager.PERMISSION_GRANTED;
        if(code==CONTACTS){if(ok)lookup();else error("Contacts access is off");}
        if(code==CALL&&selected!=null){
            if(ok)placeCall();
            else{heading("Calling access is off");hint.setText(selected.name);button("Open dialer",true,this::dial);button("Cancel",false,this::finish);}
        }
    }
    private void lookup(){
        final int id=generation;
        worker.execute(()->{
            PhoneRequest.Matches found=new PhoneRequest.Matches(request);
            try(Cursor c=getContentResolver().query(Phone.CONTENT_URI,new String[]{Phone.DISPLAY_NAME,Phone.NUMBER,Phone.TYPE},null,null,Phone.DISPLAY_NAME+" ASC")){
                if(c==null)throw new IllegalStateException();
                while(c.moveToNext()&&!Thread.currentThread().isInterrupted()){
                    int t=c.getInt(2);
                    String line=t==Phone.TYPE_MOBILE?"mobile":t==Phone.TYPE_HOME?"home":t==Phone.TYPE_WORK?"work":"other";
                    found.add(c.getString(0),c.getString(1),line);
                }
                ui.post(()->{if(active()&&id==generation)showMatches(found.choices());});
            }catch(RuntimeException ex){ui.post(()->{if(active()&&id==generation)error("Can’t read contacts");});}
        });
    }
    private void showMatches(List<PhoneRequest.Entry> matches){
        if(matches.isEmpty()){error("No matching number");return;}
        if(matches.size()>6){error("Try the full contact name");return;}
        if(matches.size()==1){choose(matches.get(0));return;}
        heading("Which contact?");hint.setText("Say an option number or cancel.");
        StringBuilder spoken=new StringBuilder("Which contact? ");
        for(int i=0;i<matches.size();i++){
            PhoneRequest.Entry item=matches.get(i);
            button((i+1)+"  "+item.name+" · "+item.label+" · "+item.ending(),false,()->choose(item));
            spoken.append(i+1).append(". ").append(item.name).append(", ").append(item.label)
              .append(", ending in ").append(digits(item.ending())).append(". ");
        }
        button("Cancel",false,this::finish);
        prompt(spoken.toString(),answer->{
            int index=PhoneRequest.option(answer,matches.size());
            if(index>=0)choose(matches.get(index));else finish();
        });
    }
    private String digits(String s){return s.replaceAll("([0-9])","$1 ");}
    private void choose(PhoneRequest.Entry entry){
        if(!active())return;
        selected=entry;heading(entry.name);
        hint.setText(entry.phone+(entry.label.isEmpty()?"":" · "+entry.label));
        if(request.kind==Kind.CALL){
            expires=SystemClock.elapsedRealtime()+35000;
            label("Say “Yes, call” or “Cancel”",16,0xff9ec6ff);
            button("Call",true,this::confirm);
            int key=generation;
            ui.postDelayed(()->{if(key==generation&&active()){error("Call cancelled");}},35000);
            prompt("Call "+entry.name+", ending in "+digits(entry.ending())+"? Say yes, call, or cancel.",
                answer->{if(PhoneRequest.confirmsCall(answer))confirm();else finish();});
        }else if(request.kind==Kind.LOOKUP||request.kind==Kind.DIAL){
            button("Open dialer",true,this::dial);
            if(request.kind==Kind.LOOKUP)prompt("I found "+entry.name+", ending in "+digits(entry.ending()),null);
        }else{
            label(request.body,17,Color.WHITE);
            button(request.kind==Kind.SMS?"Review in Messages":"Review in WhatsApp",true,this::draft);
        }
        button("Cancel",false,this::finish);
    }
    private void confirm(){
        if(!active()||waiting||selected==null||SystemClock.elapsedRealtime()>expires)return;
        stopPrompt();
        if(!CallControl.granted(this,Manifest.permission.CALL_PHONE)){
            waiting=true;requestPermissions(new String[]{Manifest.permission.CALL_PHONE},CALL);
        }else placeCall();
    }
    @SuppressWarnings("deprecation")
    private void placeCall(){
        if(!active()||selected==null||request.kind!=Kind.CALL||SystemClock.elapsedRealtime()>expires||
            !CallControl.granted(this,Manifest.permission.CALL_PHONE)||CallControl.talking(this)){
            error("Call cancelled");return;
        }
        try{
            boolean emergency=Build.VERSION.SDK_INT>=29?getSystemService(TelephonyManager.class).isEmergencyNumber(selected.phone):PhoneNumberUtils.isEmergencyNumber(selected.phone);
            if(emergency){error("Use the phone dialer");return;}
        }catch(RuntimeException ex){dial();return;}
        send(new Intent(Intent.ACTION_CALL,Uri.fromParts("tel",selected.phone,null)));
    }
    private void dial(){send(new Intent(Intent.ACTION_DIAL,Uri.fromParts("tel",selected.phone,null)));}
    private void draft(){
        if(request.kind==Kind.SMS){
            send(new Intent(Intent.ACTION_SENDTO,Uri.fromParts("smsto",selected.phone,null)).putExtra("sms_body",request.body));return;
        }
        String international=selected.phone;
        if(!international.startsWith("+")){
            try{
                String country=getSystemService(TelephonyManager.class).getSimCountryIso().toUpperCase(Locale.ROOT);
                international=PhoneNumberUtils.formatNumberToE164(selected.phone,country);
            }catch(RuntimeException e){international=null;}
        }
        if(international==null||!international.matches("\\+[1-9][0-9]{6,14}")){error("Save the number with a country code");return;}
        Uri url=Uri.parse("https://wa.me/").buildUpon().appendPath(international.substring(1)).appendQueryParameter("text",request.body).build();
        send(new Intent(Intent.ACTION_VIEW,url).setPackage("com.whatsapp"));
    }
    private void send(Intent intent){
        if(!active())return;
        used=true;stopPrompt();
        try{startActivity(intent);finish();}
        catch(RuntimeException e){used=false;error("App unavailable");}
    }
    @Override protected void onPause(){if(!waiting)stopPrompt();super.onPause();}
    @Override protected void onStop(){
        started=false;stopPrompt();WakeService.reviewing(false);super.onStop();
        if(!isFinishing())finish();
    }
    @Override protected void onDestroy(){
        worker.shutdownNow();ui.removeCallbacksAndMessages(null);
        if(speech!=null)speech.shutdown();super.onDestroy();
    }
}
