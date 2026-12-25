$ErrorActionPreference = 'Stop'
$dir = Join-Path $PSScriptRoot '../../Build/AbilityAI'
New-Item -ItemType Directory -Force -Path $dir | Out-Null
function Get-AbilityFile($url,$name,$sha) {
    $file=Join-Path $dir $name
    if ((Test-Path -LiteralPath $file) -and (Get-FileHash $file).Hash -eq $sha) {return}
    $tmp=$file+'.partial'
    curl.exe -fsSL --retry 2 $url -o $tmp
    if ($LASTEXITCODE -ne 0 -or (Get-FileHash $tmp).Hash -ne $sha) {throw "Download check failed for $name"}
    Move-Item -LiteralPath $tmp -Destination $file -Force
}
Get-AbilityFile 'https://github.com/ggml-org/llama.cpp/releases/download/b13655/llama-b13655-bin-win-cpu-x64.zip' 'llama.zip' 'c54f9ad2789acad4ca09f4400195a44321156cb953627d6d836bce79d55b26e1'
Get-AbilityFile 'https://huggingface.co/unsloth/Qwen3-4B-Instruct-2507-GGUF/resolve/main/Qwen3-4B-Instruct-2507-Q4_K_M.gguf' 'ability.gguf' '3605803b982cb64aead44f6c1b2ae36e3acdb41d8e46c8a94c6533bc4c67e597'
Expand-Archive -LiteralPath (Join-Path $dir 'llama.zip') -DestinationPath (Join-Path $dir 'runtime') -Force
Write-Output 'Local generation ready.'
