param([Parameter(Mandatory=$true)][string]$Script)
$ErrorActionPreference='Stop'
$base=Split-Path -Parent $PSCommandPath
$target=[IO.Path]::GetFullPath((Join-Path $base $Script))
if (-not $target.StartsWith($base+[IO.Path]::DirectorySeparatorChar) -or $Script -match 'render') { throw 'Only local geometry/audit scripts are permitted' }
$env:OMP_NUM_THREADS='2';$env:OPENBLAS_NUM_THREADS='2';$env:MKL_NUM_THREADS='2';$env:CUDA_VISIBLE_DEVICES='';$env:HIP_VISIBLE_DEVICES=''
$log=Join-Path $base ([IO.Path]::GetFileNameWithoutExtension($target)+'.cpu.log')
$err=Join-Path $base ([IO.Path]::GetFileNameWithoutExtension($target)+'.cpu.err.log')
$proc=Start-Process -FilePath 'C:\Program Files\Blender Foundation\Blender 5.1\blender.exe' -ArgumentList @('-b','-t','2','--python-exit-code','1','--python',('"'+$target+'"')) -WindowStyle Hidden -PassThru -RedirectStandardOutput $log -RedirectStandardError $err
try { $proc.PriorityClass='BelowNormal' } catch {}
if (-not $proc.WaitForExit(120000)) { Stop-Process -Id $proc.Id -Force; throw 'Geometry worker exceeded hard 120s budget' }
Get-Content -LiteralPath $log -Tail 60
Get-Content -LiteralPath $err -Tail 10
if ($proc.ExitCode -ne 0) { throw "Geometry worker exit $($proc.ExitCode)" }
