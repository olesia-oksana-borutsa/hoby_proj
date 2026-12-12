Option Explicit

Dim fileSystem, projectRoot, apiBinPrefix, service, processes, process, executablePath, result

Set fileSystem = CreateObject("Scripting.FileSystemObject")
projectRoot = fileSystem.GetParentFolderName(WScript.ScriptFullName)
apiBinPrefix = LCase(fileSystem.BuildPath(projectRoot, "HobbyPlatform.API\bin") & "\")

Set service = GetObject("winmgmts:\\.\root\cimv2")
Set processes = service.ExecQuery("SELECT * FROM Win32_Process WHERE Name = 'HobbyPlatform.API.exe'")

For Each process In processes
    executablePath = process.ExecutablePath
    If Not IsNull(executablePath) Then
        If LCase(Left(executablePath, Len(apiBinPrefix))) = apiBinPrefix Then
            result = process.Terminate()
            If result <> 0 Then
                MsgBox "Не вдалося завершити HobbyPlatform.API.exe (код " & result & ").", vbExclamation, "HobbySpace"
            End If
        End If
    End If
Next
