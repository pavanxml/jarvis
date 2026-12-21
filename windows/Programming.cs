using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace Jarvis
{
    internal static class Programming
    {
        internal static readonly string[] Languages={"Python","JavaScript","Java","C#","Go","TypeScript"};
        internal static readonly string[] Extensions={".py",".js",".java",".cs",".go",".ts"};
        internal static readonly string[] Files={"main.py","main.js","Main.java","Program.cs","main.go","main.ts"};
        static readonly string[] Instructions={"Python 3","JavaScript for Node.js, CommonJS","Java 17, class Main with public static void main(String[] args)","C# 5 for .NET Framework with class Program and static void Main()","Go, package main, standard library","TypeScript for Node.js 24, erasable type syntax, no dependencies"};
        const string verbs=@"(?:write|create|develop|build|generate|make)(?: and run)?";
        const string lang=@"(?:python(?: 3)?|java ?script|java|c ?sharp|c#|node(?:\.? ?js)?|go(?: ?lang)?|type ?script)";
        const string lead=@"^"+verbs+@" (?:me )?(?:(?:a|an|some|the) )?(?:(?:small|simple|basic|short) )?";
        const string program=@"(?:program|script|code|application|app)\b";
        internal static bool IsRequest(string s)
        {
            return Regex.IsMatch(s,lead+@"(?:[\w#+.-]+ ){0,5}"+program) ||
                Regex.IsMatch(s,@"^run (?:my |a |an )?(?:existing )?(?:source )?file$") ||
                Regex.IsMatch(s,@"^(?:run|open|edit|load) (?:(?:a|my|the|this|an|existing) )*(?:"+lang+@" )?(?:program|code|script|code studio|code editor|source file)$") ||
                Regex.IsMatch(s,lead+lang+@" (?:to|for|that|which) ");
        }
        internal static bool Incomplete(string s)
        {
            return Regex.IsMatch(s,@"^"+verbs+@"(?: me)?(?: a| an| some)?(?: "+lang+@")?$")
                || (IsRequest(s) && Regex.IsMatch(s,@"\b(?:to|in|for|which|that|using|and|and then)$"));
        }
        internal static int Language(string s)
        {
            var match=Regex.Match(s,@"\b"+lang+@"(?=[\s.,?!]|$)",RegexOptions.IgnoreCase);
            if(!match.Success)return 0;
            var name=match.Value.ToLowerInvariant();
            if(name.StartsWith("go"))return 4;
            if(name.StartsWith("type"))return 5;
            if(name.StartsWith("c"))return 3;
            if(name=="java")return 2;
            return name.StartsWith("python")?0:1;
        }
        internal static string Extract(string answer)
        {
            string s=answer.Trim();
            var fence=Regex.Match(s,@"\x60{3}[^\r\n]*\r?\n([\s\S]*?)\x60{3}");
            if(fence.Success)s=fence.Groups[1].Value.TrimEnd();
            return Clean(s);
        }
        internal static string Clean(string s)
        {
            if(s.Length==0 || s.Length>64000 || s.Contains("\x60\x60\x60") ||
               s.Any(c=>Char.IsControl(c) && c!='\r' && c!='\n' && c!='\t' ||
                       Char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.Format))
                throw new InvalidOperationException("Use plain source text, up to 64,000 characters.");
            var normalized=s.Replace("\r\n","\n").Replace("\r","\n").Replace("\n","\r\n");
            if(normalized.Length>64000)throw new InvalidOperationException("The program is too long.");
            return normalized;
        }
        // Keep common examples available with just the EXE, without a model.
        internal static string Example(int language,string request)
        {
            var task=Regex.Replace(request.Trim().TrimEnd('.','!','?').ToLowerInvariant(),
                lead+@"(?:"+lang+@" )?"+program+@"(?: (?:in|using) "+lang+@")?(?: (?:that|to|which|for))? ","");
            string[] body;
            if(Regex.IsMatch(task,@"^(?:(?:print|prints|say|says|display|displays|show) )?hello,? world(?: in "+lang+@")?$"))
                body=new[]{"print('Hello world')","console.log('Hello world');","System.out.println(\"Hello world\");","Console.WriteLine(\"Hello world\");",
                    "fmt.Println(\"Hello world\")","const greeting: string = 'Hello world';\nconsole.log(greeting);"};
            else if(Regex.IsMatch(task,@"^(?:(?:add|adds|sum|sum of|find the sum of|read and add) (?:two|2) numbers|addition of two numbers)$"))
                body=new[]{
                    "a, b = map(float, input().split())\nprint(a + b)",
                    "const [a, b] = require('node:fs').readFileSync(0, 'utf8').trim().split(/\\s+/).map(Number);\nconsole.log(a + b);",
                    "java.util.Scanner input = new java.util.Scanner(System.in);\nSystem.out.println(input.nextDouble() + input.nextDouble());",
                    "string[] values = Console.ReadLine().Split(' ');\nConsole.WriteLine(double.Parse(values[0]) + double.Parse(values[1]));",
                    "var a, b float64\nfmt.Scan(&a, &b)\nfmt.Println(a + b)",
                    "const [a, b]: number[] = require('node:fs').readFileSync(0, 'utf8').trim().split(/\\s+/).map(Number);\nconsole.log(a + b);"};
            else return null;
            string src=body[language];
            if(language==4)src="package main\n\nimport \"fmt\"\n\nfunc main() {\n    "+src.Replace("\n","\n    ")+"\n}";
            if(language==2 || language==3) {
                var header=language==2?"public class Main {\n    public static void main(String[] args) {":"using System;\nclass Program {\n    static void Main() {";
                src=header+"\n        "+src.Replace("\n","\n        ")+"\n    }\n}";
            }
            return Clean(src);
        }
        internal static string Generate(int language,string request,CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if(!Input.ValidText(request))throw new InvalidOperationException("Describe the program in one line.");
            var example=Example(language,request);
            if(example!=null)return example;
            if(!LocalAi.Present)throw new InvalidOperationException("Install local AI to generate custom code, or try “print hello world”.");
            using(var ai=new LocalAi()) {
                ai.Start(false,token);
                return Extract(ai.Draft(Instructions[language],request,token));
            }
        }
    }
}
