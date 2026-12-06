@echo off
setlocal
cd /d "%~dp0"

rem Release Native AOT publish into publish\. Strips PDBs/LIBs and copies runtime assets.
taskkill /f /im "JeekEasyTierManager.exe" >nul 2>nul

rd /s /q "publish" 2>nul

dotnet publish JeekEasyTierManager\JeekEasyTierManager.csproj -c Release -r win-x64 -p:PublishAot=true -o publish
if errorlevel 1 pause

dotnet publish Tools\JeekEasyTierManagerMcp\JeekEasyTierManagerMcp.csproj -c Release -r win-x64 -p:PublishAot=true -o publish
if errorlevel 1 echo Warning: MCP adapter publish failed

copy /y "bin\Languages.tab" "publish\" >nul
copy /y "bin\Setup.cmd" "publish\" >nul
copy /y "bin\dotnet-install.ps1" "publish\" >nul
xcopy /e /i /y "bin\Nssm" "publish\Nssm" >nul

del /q /s publish\*.pdb publish\*.lib 2>nul

endlocal
