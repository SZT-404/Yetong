# Test the installer's file transaction against two temporary text resources only.
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$fixture=New-Item -ItemType Directory -Path (Join-Path $root ("Build\rollback-"+[Guid]::NewGuid().ToString("N")))
$source=Get-Content -Encoding UTF8 -LiteralPath (Join-Path $root 'Installer\Setup.cs') -Raw
$start=$source.IndexOf("    static bool EqualBytes")
$end=$source.IndexOf("    static void RollOut")
$test=@"
using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
public class VerifyRollback {
    static readonly string[] files={"a.txt","b.txt"};
    static string home;
    static string FileAt(string f){return Path.Combine(home,f);}
    static void Guard(string f){if(Path.GetDirectoryName(f)!=home)throw new IOException();}
$($source.Substring($start,$end-$start))
    public static void Run(string dir){
        home=dir;
        string a=FileAt("a.txt"),b=FileAt("b.txt");
        File.WriteAllText(a,"old");File.WriteAllText(b,"old");
        bool caught=false;
        using(var locked=new FileStream(b,FileMode.Open,FileAccess.Read,FileShare.Read)){
            try{UpdateFiles(typeof(VerifyRollback).Assembly);}
            catch(IOException e){caught=e.Message.Contains("b.txt");}
        }
        if(!caught||File.ReadAllText(a)!="old"||File.ReadAllText(b)!="old")throw new Exception("Rollback failed");
        UpdateFiles(typeof(VerifyRollback).Assembly);
        if(File.ReadAllText(a)!="new"||File.ReadAllText(b)!="new")throw new Exception("Normal update failed");
    }
}
"@
Push-Location -LiteralPath $fixture.FullName
try{
    [IO.File]::WriteAllText("$fixture\input.txt","new")
    [IO.File]::WriteAllText("$fixture\Fixture.cs",$test,[Text.Encoding]::UTF8)
    & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:library /out:Fixture.dll /resource:input.txt,app/a.txt /resource:input.txt,app/b.txt Fixture.cs
    if($LASTEXITCODE){throw 'Test compile failed'}
    $assembly=[Reflection.Assembly]::LoadFile("$fixture\Fixture.dll")
    $assembly.GetType('VerifyRollback').GetMethod('Run').Invoke($null,@($fixture.FullName))
    "PASS locked destination rollback and normal update"
}finally{Pop-Location}
