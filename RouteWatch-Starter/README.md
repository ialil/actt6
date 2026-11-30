# RouteWatch - Performance Task 6

## Build and Test

From RouteWatch-Starter:

1. dotnet restore RouteWatch.sln
2. dotnet build RouteWatch.sln
3. dotnet test RouteWatch.sln --verbosity normal

## Configuration and Running

- Desktop configuration is read from appsettings.json (ApiBaseAddress and DefaultBranch) and can also be adjusted in the window for the current session.
- Local SQLite persistence is stored under %LOCALAPPDATA%\RouteWatch-Student\shipments.db when running the desktop app.
- To test against the local HubLink service, run ..\HubLink-Local-Server\Start-HubLink.cmd (or Start-HubLink-5081.cmd if port 5080 is in use), point Service address to http://127.0.0.1:5080 (or 5081), enter a branch code such as BR-001, and select Refresh from service.

## Self-Contained Windows x64 Publish

dotnet publish .\RouteWatch.Desktop\RouteWatch.Desktop.csproj -c Release -r win-x64 --self-contained true -o .\publish\win-x64

Launch .\publish\win-x64\RouteWatch.Desktop.exe directly outside Visual Studio (keeping the full publish\win-x64 directory intact).
