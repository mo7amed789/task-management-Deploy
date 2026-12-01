# Test attempting to delete the same admin concurrently
$ErrorActionPreference = 'Stop'
[System.Net.ServicePointManager]::ServerCertificateValidationCallback = { $true }

$adminCred = @{ email = 'admin1@example.com'; password = 'Admin@123' }
$login = Invoke-RestMethod -Uri 'https://localhost:7276/api/Auth/login' -Method Post -Body ($adminCred | ConvertTo-Json) -ContentType 'application/json'
$token = $login.accessToken
Write-Output "Admin token obtained (preview): $($token.Substring(0,8))..."

function Invoke-DeleteUser {
	param($token, $userId)
	try {
		$resp = Invoke-RestMethod -Uri "https://localhost:7276/api/User/$userId" -Method Delete -Headers @{ Authorization = "Bearer $token" }
		return @{ success = $true; response = $resp }
	} catch {
		return @{ success = $false; error = $_.Exception.Response.StatusCode.Value__ ; message = $_.Exception.Message }
	}
}

# Launch two parallel jobs attempting to delete the same user (id = 2)
$jobs = @()
for ($i=1; $i -le 2; $i++) {
	$jobs += Start-Job -ArgumentList $token, 2 -ScriptBlock {
		param($token, $userId)
		[System.Net.ServicePointManager]::ServerCertificateValidationCallback = { $true }
		try {
			$r = Invoke-RestMethod -Uri "https://localhost:7276/api/User/$userId" -Method Delete -Headers @{ Authorization = "Bearer $token" }
			"Deleted: $userId"
		} catch {
			$status = $null
			try { $status = $_.Exception.Response.StatusCode } catch { $status = "Unknown" }
			"Error deleting $($userId): $status - $($_.Exception.Message)"
		}
	}
}

# Wait and collect results
Wait-Job -Job $jobs
foreach ($j in $jobs) {
	Write-Output "---- Job $($j.Id) ----"
	Receive-Job -Job $j
	Remove-Job -Job $j
}

Write-Output "Test complete."