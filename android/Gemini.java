package com.pavanxml.jarvisvoice;

import android.app.*;
import android.content.Context;
import java.io.InputStream;
import android.text.InputType;
import android.view.WindowManager;
import android.widget.*;
import org.json.*;
import java.io.IOException;
import java.util.Arrays;

// The public APK only supports a session key. Personal builds can start connected.
final class Gemini {
    private static char[] session;
    private static boolean personal;
    static synchronized boolean personal(){return personal;}
    static synchronized void initialize(Context context){
        try(InputStream in=context.getAssets().open(PersonalGemini.ASSET)){
            char[] supplied=PersonalGemini.read(in);
            if(supplied==null)return;
            disconnect();
            personal=true;
            if(context.getSharedPreferences("voice",Context.MODE_PRIVATE)
                    .getBoolean(PersonalGemini.PREFERENCE,true))session=supplied;
            else Arrays.fill(supplied,'\0');
        }catch(IOException ignored){
            // Ordinary builds have no private asset. Preserve a manually started session.
            if(personal){disconnect();personal=false;}
        }
    }
    static synchronized boolean enabled(){return session!=null;}
    static synchronized void disconnect(){
        if(session!=null)Arrays.fill(session,'\0');
        session=null;
    }
    private static synchronized String currentKey(){return session==null?null:new String(session);}
    static void setup(Activity activity,Runnable changed){
        if(personal()){
            final boolean turnOn=!enabled();
            new AlertDialog.Builder(activity).setTitle(turnOn?"Turn on Gemini?":"Gemini is on")
                .setMessage("This personal APK contains your key. Keep it private. General questions go to Google as text, including while background listening is on. Turning Gemini off stops new requests.")
                .setPositiveButton(turnOn?"Turn on":"Turn off",(d,i)->{
                    activity.getSharedPreferences("voice",Context.MODE_PRIVATE).edit()
                        .putBoolean(PersonalGemini.PREFERENCE,turnOn).apply();
                    if(turnOn)initialize(activity);else disconnect();
                    changed.run();
                }).setNegativeButton("Cancel",null).show();
            return;
        }
        if(enabled()){
            new AlertDialog.Builder(activity).setTitle("Gemini is on for this session")
                .setMessage("Disconnect to forget this key now. It also clears when the app process ends.")
                .setPositiveButton("Disconnect",(d,i)->{disconnect();changed.run();})
                .setNegativeButton("Cancel",null).show();
            return;
        }
        EditText input=new EditText(activity);
        input.setHint("Your Gemini API key");
        input.setInputType(InputType.TYPE_CLASS_TEXT|InputType.TYPE_TEXT_VARIATION_PASSWORD);
        input.setSingleLine();
        input.setImportantForAutofill(android.view.View.IMPORTANT_FOR_AUTOFILL_NO);
        input.setSaveEnabled(false);
        input.setImeOptions(android.view.inputmethod.EditorInfo.IME_FLAG_NO_PERSONALIZED_LEARNING);
        int p=(int)(22*activity.getResources().getDisplayMetrics().density);
        FrameLayout wrapper=new FrameLayout(activity);
        wrapper.setPadding(p,0,p,0);wrapper.addView(input);
        AlertDialog dialog=new AlertDialog.Builder(activity).setTitle("Use Gemini this session")
            .setMessage("Sends general questions as text to Google, including while background listening is on. Keep private details out of questions. Use a free project with billing disabled to avoid charges. The key stays in this process until disconnected or closed.")
            .setView(wrapper).setPositiveButton("Use key",null).setNegativeButton("Cancel",null).create();
        dialog.getWindow().addFlags(WindowManager.LayoutParams.FLAG_SECURE);
        dialog.setOnDismissListener(d->input.getText().clear());
        dialog.show();
        dialog.getButton(AlertDialog.BUTTON_POSITIVE).setOnClickListener(v->{
            String value=input.getText().toString().trim();
            if(!value.matches("[a-zA-Z0-9._-]{25,180}")){input.setError("Check the API key format.");return;}
            synchronized(Gemini.class){disconnect();session=value.toCharArray();}
            dialog.dismiss();changed.run();
        });
    }
    static JSONObject request(String question)throws JSONException{
        String instruction="You are Jarvis, a voice assistant. Give a clear, short spoken answer in at most three sentences without markdown. You have no live information, tools, accounts or device access. Never claim you took an action. If unsure, say so.";
        JSONObject user=new JSONObject().put("role","user").put("parts",new JSONArray().put(new JSONObject().put("text",question)));
        return new JSONObject().put("contents",new JSONArray().put(user))
            .put("systemInstruction",new JSONObject().put("parts",new JSONArray().put(new JSONObject().put("text",instruction))))
            .put("generationConfig",new JSONObject().put("maxOutputTokens",512));
    }
    static String extract(JSONObject json){
        JSONArray candidates=json.optJSONArray("candidates");
        JSONObject choice=candidates==null?null:candidates.optJSONObject(0);
        JSONObject content=choice==null?null:choice.optJSONObject("content");
        JSONArray parts=content==null?null:content.optJSONArray("parts");
        StringBuilder text=new StringBuilder();
        if(parts!=null)for(int i=0;i<parts.length();i++){
            JSONObject part=parts.optJSONObject(i);
            if(part!=null&&!part.optBoolean("thought",false))text.append(part.optString("text",""));
        }
        String answer=text.toString().replaceAll("\\s+"," ").trim();
        if(answer.isEmpty())return "Gemini returned no answer. Try rephrasing.";
        return answer.length()<=650?answer:answer.substring(0,650).replaceFirst("\\s+\\S*$","")+"…";
    }
    static String ask(String question)throws JSONException,IOException{
        String key=currentKey();
        if(key==null)return "Connect Gemini in Settings first.";
        String endpoint="https://generativelanguage.googleapis.com/v1beta/models/gemini-3.5-flash-lite:generateContent";
        try{
            String response=AssistantEngine.postGemini(endpoint,key,request(question).toString());
            return enabled()?extract(new JSONObject(response)):"Gemini disconnected.";
        }catch(AssistantEngine.HttpError ex){
            if(ex.code==429)return "Gemini is at its request limit. Please try later.";
            if(ex.code==400||ex.code==401||ex.code==403)return "Gemini rejected the request. Check your key and project access.";
            if(ex.code==404)return "The Gemini model is unavailable for this project.";
            throw ex;
        }
    }
}
