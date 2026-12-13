Option Explicit

Dim shell, fileSystem, projectRoot, apiDirectory, clientDirectory
Dim apiExecutable, clientExecutable, environment, processService, processes
Dim process, command, request, attempt, statusCode, apiReady
Dim startTime, elapsed, sleepTime

Set shell = CreateObject("WScript.Shell")
Set fileSystem = CreateObject("Scripting.FileSystemObject")

projectRoot = fileSystem.GetParentFolderName(WScript.ScriptFullName)
apiDirectory = fileSystem.BuildPath(projectRoot, "HobbyPlatform.API\bin\Debug\net10.0")
clientDirectory = fileSystem.BuildPath(projectRoot, "HobbyPlatform.Client\bin\Debug\net10.0-windows10.0.19041.0\win-x64")
apiExecutable = fileSystem.BuildPath(apiDirectory, "HobbyPlatform.API.exe")
clientExecutable = fileSystem.BuildPath(clientDirectory, "HobbyPlatform.Client.exe")

If Not fileSystem.FileExists(apiExecutable) Then
    MsgBox "Не знайдено API:" & vbCrLf & apiExecutable & vbCrLf & "Спочатку зберіть HobbyPlatform.API у Debug.", vbCritical, "HobbySpace"
    WScript.Quit 1
End If

If Not fileSystem.FileExists(clientExecutable) Then
    MsgBox "Не знайдено клієнт:" & vbCrLf & clientExecutable & vbCrLf & "Спочатку зберіть HobbyPlatform.Client для Windows у Debug.", vbCritical, "HobbySpace"
    WScript.Quit 1
End If

On Error Resume Next
Set processService = GetObject("winmgmts:\\.\root\cimv2")
If Err.Number <> 0 Then
    MsgBox "Не вдалося перевірити старі процеси API: " & Err.Description, vbCritical, "HobbySpace"
    WScript.Quit 1
End If
Set processes = processService.ExecQuery("SELECT * FROM Win32_Process WHERE Name='HobbyPlatform.API.exe'")
If Err.Number <> 0 Then
    MsgBox "Не вдалося знайти старі процеси API: " & Err.Description, vbCritical, "HobbySpace"
    WScript.Quit 1
End If
On Error GoTo 0

For Each process In processes
    On Error Resume Next
    statusCode = process.Terminate
    If Err.Number <> 0 Or statusCode <> 0 Then
        MsgBox "Не вдалося завершити попередній HobbyPlatform.API.exe: " & Err.Description, vbCritical, "HobbySpace"
        WScript.Quit 1
    End If
    On Error GoTo 0
Next

startTime = Timer
Do
    On Error Resume Next
    Set processes = processService.ExecQuery("SELECT * FROM Win32_Process WHERE Name='HobbyPlatform.API.exe'")
    If Err.Number <> 0 Then
        MsgBox "Не вдалося перевірити завершення старого API: " & Err.Description, vbCritical, "HobbySpace"
        WScript.Quit 1
    End If
    On Error GoTo 0

    If processes.Count = 0 Then
        Exit Do
    End If

    WScript.Sleep 250
    elapsed = Timer - startTime
    If elapsed < 0 Then elapsed = elapsed + 86400
    If elapsed >= 5 Then
        MsgBox "Попередній HobbyPlatform.API.exe не завершився. Клієнт не запускатиметься.", vbCritical, "HobbySpace"
        WScript.Quit 1
    End If
Loop

Set environment = shell.Environment("Process")
environment("ASPNETCORE_ENVIRONMENT") = "Development"
shell.CurrentDirectory = apiDirectory
command = """" & apiExecutable & """ --urls=http://localhost:5210"
shell.Run command, 0, False

apiReady = False
attempt = 0
startTime = Timer
elapsed = 0
Do While elapsed < 14.5 And Not apiReady
    Set request = Nothing
    statusCode = 0

    On Error Resume Next
    Set request = CreateObject("MSXML2.ServerXMLHTTP.6.0")
    If Err.Number = 0 Then
        request.setTimeouts 100, 100, 100, 100
        request.open "GET", "http://localhost:5210/", False
        request.send
        If Err.Number = 0 Then
            statusCode = request.status
            If statusCode >= 100 And statusCode <= 599 Then
                apiReady = True
            End If
        End If
    End If
    Err.Clear
    On Error GoTo 0

    elapsed = Timer - startTime
    If elapsed < 0 Then elapsed = elapsed + 86400
    If Not apiReady Then
        sleepTime = 500
        If (15 - elapsed) * 1000 < sleepTime Then
            sleepTime = (15 - elapsed) * 1000
        End If
        If sleepTime > 0 Then WScript.Sleep sleepTime
    End If
    attempt = attempt + 1
    elapsed = Timer - startTime
    If elapsed < 0 Then elapsed = elapsed + 86400
Loop

If Not apiReady Then
    MsgBox "API не відповів на http://localhost:5210 протягом 15 секунд. Клієнт не запускатиметься.", vbCritical, "HobbySpace"
    WScript.Quit 2
End If

shell.CurrentDirectory = clientDirectory
shell.Run """" & clientExecutable & """", 1, False
