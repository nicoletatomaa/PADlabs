# Demonstrație pentru prioritizarea cererilor (bonus).
# Trimite simultan 15 cereri Low și apoi 15 cereri High.
# Cererile High pleacă ultimele, dar trebuie să aștepte mai puțin în coadă (X-Queue-Wait-Ms).
#
# Pentru ca o coadă să se formeze, fiecare API trebuie să proceseze o singură cerere o dată:
#   $env:PRIORITY_MAX = "1"; docker compose up -d
# Revii la normal cu:
#   Remove-Item Env:PRIORITY_MAX; docker compose up -d

param([string]$BaseUrl = "http://localhost:8081")

$run = Get-Random -Maximum 100000
$curlArgs = @("--parallel", "--parallel-immediate", "--parallel-max", "50", "-s")

function Add-Request([string]$priority, [int]$i) {
    # offset diferit la fiecare cerere, ca să nu vină din cache (cererile din cache sunt prea rapide)
    $url = "$BaseUrl/api/employees?limit=100&sortBy=salary&offset=$($i + $run % 300)&name=a"
    if ($script:curlArgs.Count -gt 5) { $script:curlArgs += "--next" }
    $script:curlArgs += @("-o", "NUL", "-H", "X-Priority: $priority",
        "-w", "%header{x-priority};%header{x-queue-wait-ms};%header{x-instance}\n", $url)
}

1..15 | ForEach-Object { Add-Request "Low" $_ }
16..30 | ForEach-Object { Add-Request "High" $_ }

$rows = & curl.exe @curlArgs | Where-Object { $_ -match ";" } | ForEach-Object {
    $p = $_.Split(";")
    [pscustomobject]@{ Prioritate = $p[0]; AsteptareMs = [int]$p[1]; Instanta = $p[2] }
}

$rows | Sort-Object AsteptareMs | Format-Table -AutoSize
$rows | Group-Object Prioritate | ForEach-Object {
    $avg = ($_.Group | Measure-Object AsteptareMs -Average).Average
    "{0,-5} -> așteptare medie {1:N0} ms ({2} cereri)" -f $_.Name, $avg, $_.Count
}
