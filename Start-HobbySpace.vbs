Option Explicit

Dim shell, fileSystem, projectRoot, apiProject, clientProject, command

Set shell = CreateObject("WScript.Shell")
Set fileSystem = CreateObject("Scripting.FileSystemObject")

projectRoot = fileSystem.GetParentFolderName(WScript.ScriptFullName)
apiProject = fileSystem.BuildPath(projectRoot, "HobbyPlatform.API\HobbyPlatform.API.csproj")
clientProject = fileSystem.BuildPath(projectRoot, "HobbyPlatform.Client\HobbyPlatform.Client.csproj")

shell.CurrentDirectory = projectRoot

command = "dotnet run --project """ & apiProject & """ --no-launch-profile -- --urls http://localhost:5210"
shell.Run command, 0, False

WScript.Sleep 3000

command = "dotnet run --project """ & clientProject & """ --framework net10.0-windows10.0.19041.0 --no-launch-profile"
shell.Run command, 0, False
