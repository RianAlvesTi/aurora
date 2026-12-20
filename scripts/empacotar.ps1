# Gera o pacote completo do Aurora (o mesmo do download): uma pasta que roda em qualquer Windows 11 de 64 bits
# sem instalar nada, o Aurora.zip dela e o "Instalar-Aurora.exe". Rodar na pasta do projeto:  .\scripts\empacotar.ps1
param([string]$Saida = (Join-Path $PSScriptRoot '..\publish'))

$ErrorActionPreference = 'Stop'
$raiz = Resolve-Path (Join-Path $PSScriptRoot '..')
$Saida = [IO.Path]::GetFullPath($Saida)
$pasta = Join-Path $Saida 'Aurora'
$obra = Join-Path $Saida 'obj'   # compilação à parte, para não mexer no Aurora que já está em uso
foreach ($d in $pasta, $obra) { if (Test-Path $d) { Remove-Item $d -Recurse -Force } }

# O ajudante primeiro: o painel procura os arquivos dele na mesma pasta de compilação.
dotnet publish "$raiz\src\AuroraAjudante\AuroraAjudante.csproj" -c Release -r win-x64 --self-contained true "-p:OutDir=$obra\" -o $pasta -nologo -v q
dotnet publish "$raiz\src\Aurora\Aurora.csproj" -c Release -r win-x64 --self-contained true -p:BuildProjectReferences=false "-p:OutDir=$obra\" -o $pasta -nologo -v q

$zip = Join-Path $Saida 'Aurora.zip'
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path $pasta -DestinationPath $zip -CompressionLevel Optimal
Remove-Item $obra -Recurse -Force

# O instalador: um arquivo só que baixa o Aurora.zip mais novo do GitHub e instala.
dotnet publish "$raiz\src\AuroraInstalar\AuroraInstalar.csproj" -c Release "-p:OutDir=$obra\" -o $Saida -nologo -v q
Remove-Item $obra -Recurse -Force
'{0}  ({1:N0} MB)' -f (Join-Path $Saida 'Instalar-Aurora.exe'), ((Get-Item (Join-Path $Saida 'Instalar-Aurora.exe')).Length / 1MB)
'{0}  ({1:N0} MB)' -f $zip, ((Get-Item $zip).Length / 1MB)
