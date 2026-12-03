# Instala o vigia da Central do TI na conta de quem roda este script (sem administrador).
# Copia Vigia-Central.ps1 para F:\Pontual-Vigia e cria a tarefa "Vigia da Central do TI", que roda a cada
# minuto enquanto a pessoa esta logada, sem abrir janela (conhost --headless).
# Desfazer:  Unregister-ScheduledTask -TaskName 'Vigia da Central do TI' -Confirm:$false

param(
    [string]$Destino = 'F:\Pontual-Vigia',
    [string]$Url = 'http://localhost:5080/api/v1/health'
)

$ErrorActionPreference = 'Stop'
$Nome = 'Vigia da Central do TI'

New-Item -ItemType Directory -Path $Destino -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Vigia-Central.ps1') -Destination $Destino -Force
$script = Join-Path $Destino 'Vigia-Central.ps1'

$quem = "$env:USERDOMAIN\$env:USERNAME"
$acao = New-ScheduledTaskAction -Execute "$env:WINDIR\System32\conhost.exe" `
    -Argument "--headless powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -File `"$script`" -Url `"$Url`""
$gatilho = New-ScheduledTaskTrigger -Once -At (Get-Date).Date -RepetitionInterval (New-TimeSpan -Minutes 1)
$conta = New-ScheduledTaskPrincipal -UserId $quem -LogonType Interactive -RunLevel Limited
$ajustes = New-ScheduledTaskSettingsSet -MultipleInstances IgnoreNew -ExecutionTimeLimit (New-TimeSpan -Minutes 2) `
    -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -StartWhenAvailable

Register-ScheduledTask -TaskName $Nome -Action $acao -Trigger $gatilho -Principal $conta -Settings $ajustes `
    -Description 'Confere a Central do TI a cada minuto e avisa na tela quando ela fica fora do ar.' -Force | Out-Null

Start-ScheduledTask -TaskName $Nome
Write-Host "Vigia instalado em $Destino para $quem (a cada minuto)."
Write-Host "Registro das quedas: $Destino\vigia.log"
