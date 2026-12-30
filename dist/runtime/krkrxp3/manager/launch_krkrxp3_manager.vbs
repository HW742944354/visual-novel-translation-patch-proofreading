Option Explicit
Dim shell, fso, base, pyw, script
Set shell = CreateObject("WScript.Shell")
Set fso = CreateObject("Scripting.FileSystemObject")
base = fso.GetParentFolderName(WScript.ScriptFullName)
pyw = shell.ExpandEnvironmentStrings("%LOCALAPPDATA%") & "\Programs\Python\Python312\pythonw.exe"
If Not fso.FileExists(pyw) Then pyw = "pythonw.exe"
script = base & "\krkrxp3_manager.py"
shell.CurrentDirectory = base
shell.Run """" & pyw & """ """ & script & """", 1, False
