package com.pavanxml.jarvisvoice;

import android.app.*;
import android.content.*;
import android.security.keystore.*;
import android.text.InputType;
import android.util.Base64;
import android.view.WindowManager;
import android.widget.*;
import org.json.JSONObject;
import javax.crypto.*;
import javax.crypto.spec.GCMParameterSpec;
import java.security.KeyStore;
import java.nio.charset.StandardCharsets;
import java.net.URI;

// A single HTTPS server, four explicit entity IDs and only turn_on / turn_off.
// The WebView never handles the bearer token or supplies the network destination.
final class HomeControl {
    private static final String KEY="jarvis-home-v1";
    private static final String[] types={"light","fan","climate","media_player"};
    private static SharedPreferences prefs(Context c){return c.getSharedPreferences("home",Context.MODE_PRIVATE);}
    static boolean paired(Context c){return prefs(c).contains("config");}
    private static SecretKey key(boolean create)throws Exception{
        KeyStore ks=KeyStore.getInstance("AndroidKeyStore");
        ks.load(null);
        if(ks.containsAlias(KEY))return (SecretKey)ks.getKey(KEY,null);
        if(!create)throw new IllegalStateException();
        KeyGenerator gen=KeyGenerator.getInstance("AES","AndroidKeyStore");
        gen.init(new KeyGenParameterSpec.Builder(KEY,KeyProperties.PURPOSE_ENCRYPT|KeyProperties.PURPOSE_DECRYPT)
            .setBlockModes(KeyProperties.BLOCK_MODE_GCM).setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE).build());
        return gen.generateKey();
    }
    static boolean validServer(String url){
        try{
            URI uri=new URI(url);
            return "https".equals(uri.getScheme())&&uri.getHost()!=null&&uri.getRawUserInfo()==null&&
                uri.getRawQuery()==null&&uri.getRawFragment()==null&&uri.getRawPath().isEmpty()&&
                uri.getPort()!=0&&uri.getPort()<=65535;
        }catch(Exception ex){return false;}
    }
    static boolean validEntity(String type,String id){
        return type.matches("light|fan|climate|media_player")&&id.matches(type+"\\.[a-z0-9_]{1,100}")&&
            !id.equals(type+".all");
    }
    static void save(Context c,JSONObject config)throws Exception{
        Cipher cipher=Cipher.getInstance("AES/GCM/NoPadding");
        cipher.init(Cipher.ENCRYPT_MODE,key(true));
        byte[] data=cipher.doFinal(config.toString().getBytes(StandardCharsets.UTF_8));
        prefs(c).edit().putString("config",Base64.encodeToString(data,Base64.NO_WRAP))
            .putString("iv",Base64.encodeToString(cipher.getIV(),Base64.NO_WRAP)).apply();
    }
    static JSONObject load(Context c)throws Exception{
        SharedPreferences p=prefs(c);
        Cipher cipher=Cipher.getInstance("AES/GCM/NoPadding");
        cipher.init(Cipher.DECRYPT_MODE,key(false),new GCMParameterSpec(128,Base64.decode(p.getString("iv",""),Base64.NO_WRAP)));
        return new JSONObject(new String(cipher.doFinal(Base64.decode(p.getString("config",""),Base64.NO_WRAP)),StandardCharsets.UTF_8));
    }
    static void setup(Activity a){
        if(paired(a)){
            new AlertDialog.Builder(a).setTitle("Home Assistant connected")
                .setMessage("To change devices, disconnect and enter your new settings. Revoke unused tokens on your server.")
                .setNegativeButton("Close",null).setPositiveButton("Disconnect",(d,i)->prefs(a).edit().clear().apply()).show();
            return;
        }
        ScrollView scroll=new ScrollView(a);
        LinearLayout form=new LinearLayout(a);
        int pad=(int)(20*a.getResources().getDisplayMetrics().density);
        form.setOrientation(LinearLayout.VERTICAL);form.setPadding(pad,pad,pad,pad);scroll.addView(form);
        TextView description=new TextView(a);
        description.setText("Enter your own trusted HTTPS server and a dedicated non-admin token. Anyone within earshot can switch these devices on or off while listening is active and the phone is unlocked. Leave unused fields blank.");
        form.addView(description);
        String[] hints={"https://home.example.com","Long-lived access token","light.living_room","fan.bedroom","climate.ac","media_player.tv"};
        EditText[] fields=new EditText[6];
        for(int i=0;i<hints.length;i++){
            EditText f=fields[i]=new EditText(a);f.setHint(hints[i]);f.setSingleLine();
            f.setImportantForAutofill(android.view.View.IMPORTANT_FOR_AUTOFILL_NO);
            f.setInputType(InputType.TYPE_CLASS_TEXT|(i==1?InputType.TYPE_TEXT_VARIATION_PASSWORD:InputType.TYPE_TEXT_VARIATION_URI));
            form.addView(f);
        }
        AlertDialog dialog=new AlertDialog.Builder(a).setTitle("Connect Home Assistant").setView(scroll)
            .setNegativeButton("Cancel",null).setPositiveButton("Save on phone",null).create();
        dialog.getWindow().addFlags(WindowManager.LayoutParams.FLAG_SECURE);
        dialog.show();
        dialog.getButton(AlertDialog.BUTTON_POSITIVE).setOnClickListener(v->{
            String url=fields[0].getText().toString().trim().replaceFirst("/$","");
            String token=fields[1].getText().toString().trim();
            if(!validServer(url)){fields[0].setError("Use an HTTPS origin without a path.");return;}
            if(!token.matches("[A-Za-z0-9._-]{20,4096}")){fields[1].setError("Check the access token.");return;}
            try{
                JSONObject data=new JSONObject().put("url",url).put("token",token);
                for(int i=0;i<types.length;i++){
                    String id=fields[i+2].getText().toString().trim();
                    if(id.isEmpty())continue;
                    if(!validEntity(types[i],id)){fields[i+2].setError("Use a single "+types[i]+" entity.");return;}
                    data.put(types[i],id);
                }
                if(data.length()==2){fields[2].setError("Enter at least one device.");return;}
                save(a,data);dialog.dismiss();
                Toast.makeText(a,"Settings saved. Try a device command.",Toast.LENGTH_LONG).show();
            }catch(Exception ex){Toast.makeText(a,"Could not save encrypted settings.",Toast.LENGTH_LONG).show();}
        });
    }
    static String send(Context c,DeviceRequest r)throws Exception{
        if(!paired(c))return "Connect Home Assistant in Jarvis settings first.";
        JSONObject config=load(c);
        String id=config.optString(r.label),base=config.getString("url");
        if(!validEntity(r.label,id)||!validServer(base))return "That device is not configured.";
        if(!CallControl.unlocked(c)||CallControl.talking(c)||!paired(c))return "Home request cancelled.";
        String action=r.value==1?"turn_on":"turn_off";
        AssistantEngine.fetch(base+"/api/services/"+r.label+"/"+action,config.getString("token"),new JSONObject().put("entity_id",id).toString());
        return "Home Assistant accepted the "+(r.value==1?"on":"off")+" request.";
    }
}
