package com.pavanxml.jarvisvoice;

import java.text.Normalizer;
import java.util.*;
import java.util.regex.*;

// This is the only parser used for phone requests in the activity and service.
final class PhoneRequest {
    enum Kind { CALL, DIAL, LOOKUP, SMS, WHATSAPP }
    final Kind kind;
    final String target,body,line;
    PhoneRequest(Kind kind,String person,String body){
        String name=person.trim().replaceAll("[.!?]+$","").trim();
        Matcher which=match("(.+?)(?:['’]s| on| at)? (?:the )?(mobile|home|work)(?: phone| number)?",name);
        line=which==null?"":which.group(2).toLowerCase(Locale.ROOT);
        target=which==null?name:which.group(1).trim();
        this.kind=kind;this.body=body;
    }
    private static Matcher match(String pattern,String s){
        Matcher m=Pattern.compile(pattern,Pattern.CASE_INSENSITIVE|Pattern.UNICODE_CASE).matcher(s);
        return m.matches()?m:null;
    }
    static PhoneRequest parse(String raw){
        if(raw==null||raw.length()>1700)return null;
        String s=raw.trim().replaceFirst("(?i)^(?:hey[, ]+jarvis[,!. ]+)?(?:please )?","").trim();
        Matcher m=match("(call|dial|phone|make a call to) (.+?)(?: please)?[.!?]*",s);
        if(m!=null){
            String name=m.group(2);
            if(name.matches("(?i).*\\b(whats\\s*app|facetime|telegram|video call|emergency|on speaker)\\b.*"))return null;
            return new PhoneRequest(m.group(1).equalsIgnoreCase("dial")?Kind.DIAL:Kind.CALL,name,"");
        }
        m=match("(?:find contact|show contact|look up contact|(?:find|show|what is|what['’]s) (?:the )?(?:phone )?number (?:for|of)) (.+)",s);
        if(m!=null)return new PhoneRequest(Kind.LOOKUP,m.group(1),"");
        m=match("(?:show|what is|what['’]s) (.+?)['’]s (?:phone )?number[?.!]?",s);
        if(m!=null)return new PhoneRequest(Kind.LOOKUP,m.group(1),"");
        m=match("(?:(?:send|write|draft) (?:a )?)?(whats\\s*app(?: message)?|text(?: message)?|sms|message)(?: to)? (.+?)(?: (?:saying|that says|and say|and type) |[:,] )(.+)",s);
        if(m!=null&&!m.group(2).isEmpty()){
            boolean wa=m.group(1).toLowerCase(Locale.ROOT).startsWith("whats");
            return new PhoneRequest(wa?Kind.WHATSAPP:Kind.SMS,m.group(2),m.group(3).trim());
        }
        return null;
    }
    static String number(String raw){
        String s=raw.trim().replaceAll("[()\\s.\\-]","");
        return s.matches("\\+?[0-9]{7,15}")?s:"";
    }
    static String nameKey(String s){
        return Normalizer.normalize(s,Normalizer.Form.NFKC).toLowerCase(Locale.ROOT)
            .replaceAll("[^\\p{L}\\p{M}\\p{N}]+"," ").trim();
    }
    static String spokenNumber(String s){
        StringBuilder result=new StringBuilder();
        for(String w:s.toLowerCase(Locale.ROOT).trim().split("\\s+")){
            int i=Arrays.asList("zero","one","two","three","four","five","six","seven","eight","nine").indexOf(w);
            if(i>=0)result.append(i);
            else if(w.equals("oh"))result.append('0');
            else if(w.equals("plus"))result.append('+');
            else result.append(w);
        }
        return number(result.toString());
    }
    boolean validName(){
        return !nameKey(target).isEmpty()&&target.length()<=90&&target.matches(".*\\p{L}.*")&&!target.matches(".*[;*#+,].*");
    }
    static final class Entry {
        final String name,phone,label;
        Entry(String name,String phone,String label){this.name=name;this.phone=phone;this.label=label;}
        String ending(){return phone.substring(Math.max(0,phone.length()-4));}
    }
    static final class Matches {
        final String query,line;
        final Map<String,Entry> exact=new LinkedHashMap<>(),prefix=new LinkedHashMap<>();
        Matches(PhoneRequest r){query=nameKey(r.target);line=r.line;}
        void add(String name,String raw,String label){
            if(name==null||raw==null||(!line.isEmpty()&&!label.equals(line)))return;
            String key=nameKey(name);
            Map<String,Entry> results=key.equals(query)?exact:key.startsWith(query+" ")?prefix:null;
            if(results==null||results.size()>=7)return;
            String phone=number(raw);
            if(!phone.isEmpty()&&!results.containsKey(phone))results.put(phone,new Entry(name,phone,label));
        }
        List<Entry> choices(){return new ArrayList<>((exact.isEmpty()?prefix:exact).values());}
    }
    static int option(String text,int count){
        String s=text.trim().toLowerCase(Locale.ROOT).replaceAll("[.!?]+$","").replaceFirst("^(?:option |number )","");
        int n=Arrays.asList("one","two","three","four","five","six").indexOf(s);
        if(n<0&&s.matches("[1-6]"))n=s.charAt(0)-'1';
        return n>=0&&n<count?n:-1;
    }
    static boolean confirmsCall(String s){
        return s!=null&&s.trim().toLowerCase(Locale.ROOT).replaceAll("[.!?]+$","").replaceAll("[, ]+"," ").matches("yes call|confirm call|call now");
    }
}
