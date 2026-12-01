# Libera o Postgres deste PC (192.168.0.128) para a Central de RH do Erick (192.168.0.249).
# Somente rh_app, somente pontual_homolog, somente a partir de 192.168.0.249.
# Rodar no PowerShell COMO ADMINISTRADOR.
$ErrorActionPreference = 'Stop'
$pg   = 'F:\Program Files\PostgreSQL\19'
$data = "$pg\data"

# 1) Escutar a rede. O postgresql.conf ja diz '*', mas o postgresql.auto.conf forcava 'localhost' por cima.
$env:PGPASSWORD = (Select-String 'F:\Projetos\Terminal-Pontual\.env' -Pattern '^POSTGRES_PASSWORD=(.*)$').Matches[0].Groups[1].Value
& "$pg\bin\psql.exe" -h localhost -U postgres -d postgres -c "ALTER SYSTEM SET listen_addresses = '*';"

# 2) Autorizar so o rh_app, so na homologacao, so desta maquina
$hba = "$data\pg_hba.conf"
if (-not (Select-String $hba -Pattern '192\.168\.0\.249/32' -Quiet)) {
    Copy-Item $hba "$hba.bak-20261201"
    Add-Content $hba "`r`n# Central de RH do Erick (01/12/2026)`r`nhost    pontual_homolog rh_app          192.168.0.249/32        scram-sha-256" -Encoding ascii
}

# 3) Firewall: porta 5432 so para 192.168.0.249
if (-not (Get-NetFirewallRule -DisplayName 'Postgres RH Erick' -ErrorAction SilentlyContinue)) {
    New-NetFirewallRule -DisplayName 'Postgres RH Erick' -Direction Inbound -Protocol TCP -LocalPort 5432 -RemoteAddress 192.168.0.249 -Action Allow -Profile Any | Out-Null
}

# 4) Reiniciar o servico
Restart-Service postgresql-x64-19
Start-Sleep 3
netstat -ano | Select-String ':5432 .*LISTEN'
Write-Host 'Pronto. Deve aparecer 0.0.0.0:5432 acima.'
