package com.pavanxml.jarvisvoice;

import android.Manifest;
import android.content.pm.PackageManager;
import android.graphics.Color;
import android.inputmethodservice.InputMethodService;
import android.text.InputType;
import android.view.*;
import android.view.inputmethod.*;
import android.widget.*;

// Dictation only. No reads from the target field, logging, auto-send, or chat access.
public final class VoiceKeyboard extends InputMethodService {
    private Voice speech;
    private Wake wake;
    private Button listen,insert,hands;
    private TextView preview;
    private boolean blocked,shown,recording;
    private String draft="";
    private String idle="Say “Hey Jarvis”, then wait for Listening.";
    private boolean enabled(){return getSharedPreferences("keyboard",MODE_PRIVATE).getBoolean("wake",false);}
    private boolean allowed(){return !CallControl.talking(this)&&checkSelfPermission(Manifest.permission.RECORD_AUDIO)==PackageManager.PERMISSION_GRANTED;}
    @Override public void onCreate(){
        super.onCreate();speech=new Voice(this);wake=new Wake(this);
    }
    @Override public boolean onEvaluateFullscreenMode(){return false;}
    private Button action(LinearLayout row,String text,Runnable run){
        Button b=new Button(this);b.setAllCaps(false);b.setTextSize(14);b.setText(text);
        b.setOnClickListener(v->run.run());row.addView(b,new LinearLayout.LayoutParams(0,-2,1));return b;
    }
    @Override public View onCreateInputView(){
        LinearLayout main=new LinearLayout(this);
        main.setOrientation(LinearLayout.VERTICAL);main.setPadding(20,18,20,18);
        main.setBackgroundColor(Color.rgb(10,18,34));
        preview=new TextView(this);preview.setTextColor(Color.WHITE);preview.setTextSize(17);preview.setMaxLines(4);
        preview.setMovementMethod(android.text.method.ScrollingMovementMethod.getInstance());
        preview.setMinLines(2);preview.setPadding(14,8,14,12);main.addView(preview);
        LinearLayout top=new LinearLayout(this);main.addView(top);
        listen=action(top,"Dictate",()->{if(recording)clear();else dictate();});
        action(top,"Discard",this::clear);
        insert=action(top,"Insert",()->{
            if(blocked||!shown||draft.isEmpty())return;
            InputConnection c=getCurrentInputConnection();
            if(c!=null&&c.commitText(draft,1))clear();
            else preview.setText("Can’t insert here. Select an editable field.");
        });
        LinearLayout bottom=new LinearLayout(this);main.addView(bottom);
        hands=action(bottom,"Hey Jarvis: off",()->{
            getSharedPreferences("keyboard",MODE_PRIVATE).edit().putBoolean("wake",!enabled()).apply();clear();
        });
        action(bottom,"Switch keyboard",()->getSystemService(InputMethodManager.class).showInputMethodPicker());
        return main;
    }
    private void end(){wake.stop();speech.stop();recording=false;draft="";if(preview!=null)preview.setText("");}
    private void clear(){
        end();
        if(!shown)return;
        boolean can=!blocked&&allowed();
        insert.setEnabled(false);listen.setEnabled(can);hands.setEnabled(can);
        listen.setText("Dictate");hands.setText(enabled()?"Hey Jarvis: on":"Hey Jarvis: off");
        if(!can){preview.setText(blocked?"Voice is off for protected fields. Switch keyboards.":"Open JARVIS → Settings → Voice keyboard and allow the mic.");return;}
        preview.setText("Tap Dictate or enable “Hey Jarvis” here.");
        if(enabled()){
            preview.setText("Starting wake word…");
            wake.start(()->preview.setText(idle),this::dictate,()->preview.setText("Wake word unavailable. Tap Dictate or switch keyboards."));
        }
    }
    private void dictate(){
        if(!shown||blocked||!allowed())return;
        end();recording=true;insert.setEnabled(false);listen.setText("Stop");
        preview.setText("Listening…");
        speech.start("en-IN",(error,text)->{
            if(!shown||blocked)return;
            if(text.isEmpty()){
                clear();preview.setText("No dictation. Check speech services or try again.");return;
            }
            recording=false;listen.setText("Retry");draft=text;preview.setText(draft);
            insert.setEnabled(true);
        });
    }
    @Override public void onStartInputView(EditorInfo e,boolean restarting){
        super.onStartInputView(e,restarting);
        int type=e.inputType&InputType.TYPE_MASK_CLASS,v=e.inputType&InputType.TYPE_MASK_VARIATION;
        blocked=type!=InputType.TYPE_CLASS_TEXT||v==InputType.TYPE_TEXT_VARIATION_PASSWORD||
                v==InputType.TYPE_TEXT_VARIATION_VISIBLE_PASSWORD||v==InputType.TYPE_TEXT_VARIATION_WEB_PASSWORD||
                (e.imeOptions&EditorInfo.IME_FLAG_NO_PERSONALIZED_LEARNING)!=0;
        WakeService.keyboardVisible(true);shown=true;clear();
    }
    private void hide(){shown=false;end();WakeService.keyboardVisible(false);}
    @Override public void onFinishInputView(boolean f){hide();super.onFinishInputView(f);}
    @Override public void onWindowHidden(){hide();super.onWindowHidden();}
    @Override public void onDestroy(){hide();super.onDestroy();}
}
