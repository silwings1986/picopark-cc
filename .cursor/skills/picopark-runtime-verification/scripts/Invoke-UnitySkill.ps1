param(
    [Parameter(Mandatory = $true)]
    [int]$Port,

    [Parameter(Mandatory = $true)]
    [string]$Skill,

    [string]$Payload = "{}",

    [string]$AgentId = "Codex"
)

$headers = @{ "X-Agent-Id" = $AgentId }
$body = $Payload

if ([string]::IsNullOrWhiteSpace($body)) {
    $body = "{}"
}

Invoke-RestMethod `
    -Uri ("http://127.0.0.1:{0}/skill/{1}" -f $Port, $Skill) `
    -Method Post `
    -Headers $headers `
    -ContentType "application/json; charset=utf-8" `
    -Body $body
