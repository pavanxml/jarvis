package com.pavanxml.jarvisvoice;

import java.io.IOException;
import java.io.InputStream;
import java.util.Arrays;

// A private build is itself a credential. Never ship its asset in public builds.
// No key is written to preferences, returned to JavaScript or included in logs.
final class PersonalGemini {
    static final String ASSET="personal/gemini.key";
    static final String PREFERENCE="personalGeminiEnabled";

    static char[] read(InputStream input)throws IOException{
        char[] buf=new char[180];
        int length=0;
        try{
            int b;
            while((b=input.read())!=-1){
                if(length==buf.length||!(b>='A'&&b<='Z'||b>='a'&&b<='z'||b>='0'&&b<='9'||
                        b=='.'||b=='_'||b=='-'))return null;
                buf[length++]=(char)b;
            }
            return length>=25?Arrays.copyOf(buf,length):null;
        }finally{Arrays.fill(buf,'\0');}
    }
}
