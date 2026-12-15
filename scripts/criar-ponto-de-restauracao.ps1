# Cria um ponto de restauração antes de o Aurora mudar o visual do Windows.
# Rodar no "Terminal (Administrador)".
# O Windows só deixa criar um ponto por dia; por isso este script libera a criação
# só durante este comando e depois devolve a regra como estava.

$chave = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\SystemRestore'
$antes = (Get-ItemProperty $chave -Name SystemRestorePointCreationFrequency -ErrorAction SilentlyContinue).SystemRestorePointCreationFrequency

Enable-ComputerRestore -Drive 'C:\'
Set-ItemProperty $chave -Name SystemRestorePointCreationFrequency -Value 0 -Type DWord
try {
    Checkpoint-Computer -Description 'Antes do Aurora' -RestorePointType MODIFY_SETTINGS
    Write-Host 'Ponto de restauração "Antes do Aurora" criado.' -ForegroundColor Green
} finally {
    if ($null -eq $antes) { Remove-ItemProperty $chave -Name SystemRestorePointCreationFrequency }
    else { Set-ItemProperty $chave -Name SystemRestorePointCreationFrequency -Value $antes -Type DWord }
}
Get-ComputerRestorePoint | Select-Object -Last 3 | Format-Table CreationTime, Description
