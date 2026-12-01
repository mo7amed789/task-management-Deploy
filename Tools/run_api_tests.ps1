$ErrorActionPreference = 'Stop'
# Accept self-signed dev certificates for local HTTPS calls
[System.Net.ServicePointManager]::ServerCertificateValidationCallback = { $true }
$body = @{ email = 'testuser@example.com'; password = 'Password123!' }
Write-Output '--- Register user (if not exists) ---'
try {
	$regBody = @{ name = 'testuser'; email = $body.email; password = $body.password } | ConvertTo-Json
$reg = Invoke-RestMethod -Uri 'https://localhost:7276/api/Auth/register' -Method Post -Body $regBody -ContentType 'application/json'
	$reg | ConvertTo-Json -Depth 10 | Write-Output
} catch {
	Write-Output "Register returned: $($_.Exception.Response.StatusCode) - assuming user exists, continuing to login"
}

Write-Output '--- Login user ---'
$login = Invoke-RestMethod -Uri 'https://localhost:7276/api/Auth/login' -Method Post -Body ($body | ConvertTo-Json) -ContentType 'application/json'
$login | ConvertTo-Json -Depth 10 | Write-Output
$token = $login.accessToken
Write-Output "User token: $token"

Write-Output '--- Get /api/User/me with raw token header ---'
$user = Invoke-RestMethod -Uri 'https://localhost:7276/api/User/me' -Method Get -Headers @{ Authorization = "Bearer $token" } -ContentType 'application/json'
$user | ConvertTo-Json -Depth 10 | Write-Output

Write-Output '--- Create Task ---'
$body = @{ title = 'Test Task'; description = 'Created by automated test' } | ConvertTo-Json
$task = Invoke-RestMethod -Uri 'https://localhost:7276/api/Task' -Method Post -Body $body -ContentType 'application/json' -Headers @{ Authorization = "Bearer $token" }
$task | ConvertTo-Json -Depth 10 | Write-Output

Write-Output '--- Get Tasks ---'
$tasks = Invoke-RestMethod -Uri 'https://localhost:7276/api/Task' -Method Get -Headers @{ Authorization = "Bearer $token" }
$tasks | ConvertTo-Json -Depth 10 | Write-Output

Write-Output '--- Update Task ---'
$firstId = $tasks[0].Id
$body = @{ title = 'Updated Task'; description = 'Updated by test'; status = 'InProgress' } | ConvertTo-Json
$updated = Invoke-RestMethod -Uri "https://localhost:7276/api/Task/$firstId" -Method Put -Headers @{ Authorization = "Bearer $token" } -Body $body -ContentType 'application/json'
$updated | ConvertTo-Json -Depth 10 | Write-Output

Write-Output '--- Delete Task ---'
Invoke-RestMethod -Uri "https://localhost:7276/api/Task/$firstId" -Method Delete -Headers @{ Authorization = "Bearer $token" } | Out-Null
Write-Output "Deleted task $firstId"

Write-Output '--- Login Admin and Get All Users ---'
$body = @{ email = 'admin1@example.com'; password = 'Admin@123' } | ConvertTo-Json
$adminLogin = Invoke-RestMethod -Uri 'https://localhost:7276/api/Auth/login' -Method Post -Body $body -ContentType 'application/json'
$adminToken = $adminLogin.accessToken
Write-Output "Admin token: $adminToken"
$allUsers = Invoke-RestMethod -Uri 'https://localhost:7276/api/User' -Method Get -Headers @{ Authorization = "Bearer $adminToken" }
$allUsers | ConvertTo-Json -Depth 10 | Write-Output

Write-Output '--- Tests completed ---'