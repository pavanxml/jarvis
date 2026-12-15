package com.pavanxml.jarvisvoice;

import android.content.*;
import android.net.Uri;
import android.os.*;
import org.json.*;
import java.io.*;
import java.net.*;
import java.nio.charset.StandardCharsets;
import java.util.concurrent.*;
import javax.net.ssl.HttpsURLConnection;

// No cloud audio uploads. Only an opted-in lookup sends a topic or city.
final class AssistantEngine {
    private static final ExecutorService worker=Executors.newFixedThreadPool(2);
    private final Handler main=new Handler(Looper.getMainLooper());
    private final AssistantSkills.Conversation conversation=new AssistantSkills.Conversation();
    private volatile long generation;
    interface Reply {void done(String text);}
    void cancel(){generation++;main.removeCallbacksAndMessages(null);}
    void clear(){cancel();conversation.clear();}
    static boolean online(Context c){return c.getSharedPreferences("voice",Context.MODE_PRIVATE).getBoolean("lookups",false);}
    void run(Context context,DeviceRequest request,Reply reply){
        cancel();
        final Context c=context.getApplicationContext();
        final long token=generation;
        Reply done=answer->{
            if(token!=generation)return;
            cancel();
            if(request.kind.matches("knowledge|gemini|weather|reply|quiz|story|joke|fact|coin|dice|briefing|battery"))
                conversation.remember(answer,SystemClock.elapsedRealtime());
            reply.done(answer);
        };
        if(!request.kind.matches("home|weather|knowledge|gemini")){
            String local=conversation.local(request,SystemClock.elapsedRealtime());
            done.done(local!=null?local:DeviceTools.apply(c,request));return;
        }
        boolean home=request.kind.equals("home");
        boolean useGemini=request.kind.equals("gemini")||(request.kind.equals("knowledge")&&Gemini.enabled());
        if(useGemini&&!Gemini.enabled()){done.done("Connect Gemini in Jarvis settings for that question.");return;}
        if(!home&&!useGemini&&!online(c)){
            done.done("Turn on online answers in Jarvis settings to look that up.");return;
        }
        String failure=home?"I couldn't confirm that command. Check your Home Assistant server.":"I couldn't get a result. Check the connection or try another name.";
        main.postDelayed(()->done.done(failure),11000);
        worker.execute(()->{
            if(generation!=token)return;
            try{
                String answer=useGemini?Gemini.ask(request.label):home?HomeControl.send(c,request):request.kind.equals("weather")?weather(request):wiki(request.label.replaceFirst("^(?:who is|who was|what is|what are|explain|tell me about|define|wikipedia) ",""));
                main.post(()->done.done(answer));
            }catch(Exception ex){main.post(()->done.done(failure));}
        });
    }
    static String fetch(String url,String token,String body)throws IOException{
        return http(url,token,body,false);
    }
    static class HttpError extends IOException {
        final int code;
        HttpError(int status){code=status;}
    }
    static String postGemini(String url,String key,String json)throws IOException{
        if(!url.startsWith("https://generativelanguage.googleapis.com/"))throw new IOException();
        return http(url,key,json,true);
    }
    private static String http(String url,String token,String body,boolean google)throws IOException{
        HttpsURLConnection http=(HttpsURLConnection)new URL(url).openConnection();
        try{
            http.setInstanceFollowRedirects(false);
            http.setUseCaches(false);http.setConnectTimeout(3000);http.setReadTimeout(google?9000:4300);
            http.setRequestProperty("User-Agent","JarvisAndroid/1.4 (https://github.com/pavanxml/jarvis)");
            http.setRequestProperty("Accept","application/json");
            if(body!=null){
                http.setRequestMethod("POST");http.setDoOutput(true);
                http.setRequestProperty("Content-Type","application/json");
                if(google)http.setRequestProperty("x-goog-api-key",token);
                else http.setRequestProperty("Authorization","Bearer "+token);
                byte[] bytes=body.getBytes(StandardCharsets.UTF_8);
                http.setFixedLengthStreamingMode(bytes.length);
                try(OutputStream out=http.getOutputStream()){out.write(bytes);}
            }
            int code=http.getResponseCode();
            if(code!=200)throw new HttpError(code);
            if(body!=null&&!google)return "";
            try(InputStream in=http.getInputStream();ByteArrayOutputStream data=new ByteArrayOutputStream()){
                byte[] buf=new byte[4096];int n;
                while((n=in.read(buf))!=-1){
                    if(data.size()+n>256*1024)throw new IOException();
                    data.write(buf,0,n);
                }
                return data.toString("UTF-8");
            }
        }finally{http.disconnect();}
    }
    static String summary(JSONObject data)throws JSONException{
        JSONObject pages=data.getJSONObject("query").getJSONObject("pages");
        if(pages.length()!=1)return "I couldn't find a single matching Wikipedia article.";
        JSONObject page=pages.getJSONObject(pages.keys().next());
        String text=page.optString("extract","").replaceAll("\\s+"," ").trim();
        if(text.isEmpty()||text.contains("may refer to:"))return "Try a more specific Wikipedia topic.";
        if(text.length()>370)text=text.substring(0,370).replaceFirst("\\s+\\S*$","")+"…";
        return "Wikipedia says "+text;
    }
    private static String wiki(String topic)throws Exception{
        return summary(new JSONObject(fetch("https://en.wikipedia.org/w/api.php?action=query&format=json&prop=extracts&exintro=1&explaintext=1&exsentences=2&redirects=1&titles="+Uri.encode(topic),null,null)));
    }
    static String forecast(String place,JSONObject data,int day)throws JSONException{
        JSONObject daily=data.getJSONObject("daily");
        long max=Math.round(daily.getJSONArray("temperature_2m_max").getDouble(day));
        long min=Math.round(daily.getJSONArray("temperature_2m_min").getDouble(day));
        int chance=daily.getJSONArray("precipitation_probability_max").optInt(day,-1);
        String intro=day==1?"Tomorrow in "+place:place+" is at "+Math.round(data.getJSONObject("current").getDouble("temperature_2m"))+" degrees Celsius";
        return intro+". High "+max+", low "+min+" degrees Celsius."+(chance>=0?" Chance of precipitation "+chance+" percent.":"")+" From Open-Meteo.";
    }
    private static String weather(DeviceRequest r)throws Exception{
        JSONArray locations=new JSONObject(fetch("https://geocoding-api.open-meteo.com/v1/search?name="+Uri.encode(r.label)+"&count=1",null,null)).optJSONArray("results");
        if(locations==null||locations.length()==0)return "I couldn't find that city.";
        JSONObject city=locations.getJSONObject(0);
        String url="https://api.open-meteo.com/v1/forecast?latitude="+city.getDouble("latitude")+"&longitude="+city.getDouble("longitude")+
            "&current=temperature_2m&daily=temperature_2m_max,temperature_2m_min,precipitation_probability_max&timezone=auto&forecast_days=2";
        return forecast(city.getString("name")+", "+city.optString("country",""),new JSONObject(fetch(url,null,null)),r.value);
    }
}
