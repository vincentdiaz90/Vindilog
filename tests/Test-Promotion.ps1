#requires -Version 7.4
$ErrorActionPreference='Stop'
$root="$PSScriptRoot/../scripts"
$dir=Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid())
$null=New-Item -Type Directory $dir
$old=$env:PROMOTION_APPROVAL
$oldTemp=$env:RUNNER_TEMP
function Assert-Blocked($Operation,$Message) {
    try { & $Operation } catch { if ($_.Exception.Message -match $Message) {return}; throw }
    throw "Refus attendu : $Message"
}
try {
    $env:RUNNER_TEMP=$dir
    Copy-Item "$root/Test-Promotion.ps1" $dir
    '{"targets":{"test":"https://a.crm.dynamics.com","uat":"https://b.crm.dynamics.com"},"predecessors":{"uat":"test"}}' | Set-Content "$dir/environments.json"
    {
      function Read-ReleaseApi { @{name='receipt-test-44-900';workflow_run=@{id=900}} }
      function Test-ReleaseRun { $true }
      function Expand-VerifiedFile { $receipt | ConvertTo-Json | Set-Content $args[3] }
    }.ToString() | Set-Content "$dir/Release.ps1"
    $proof=@{artifactId=44;sha256='abc';solution='Lab';target='uat';targetUrl='https://b.crm.dynamics.com';expires=[datetime]::UtcNow.AddHours(1);decision='approved';receiptId=100}
    $receipt=@{action='import';target='test';url='https://a.crm.dynamics.com';solution='Lab';sha256='abc';artifactId=44;version='1.0.0.1';run=900}
    $check={ & "$dir/Test-Promotion.ps1" uat 44 Lab abc 1.0.0.1 }
    $env:PROMOTION_APPROVAL=''
    Assert-Blocked $check 'manquante'
    $env:PROMOTION_APPROVAL=$proof | ConvertTo-Json
    & $check
    $receipt.sha256='changed'
    Assert-Blocked $check 'incompatible'
    $proof.expires=[datetime]::UtcNow.AddHours(-1)
    $env:PROMOTION_APPROVAL=$proof | ConvertTo-Json
    Assert-Blocked $check 'expirée'
    function az { $global:LASTEXITCODE=0; 'fake' }
    $mockFlow = @{category=5;statecode=1;resourceid='demo'}
    function Invoke-RestMethod {
        param($Uri)
        if ($Uri -like '*/workflows(*)*') { return $mockFlow }
        @{Value='demo'}
    }
    $package="$dir/sample.zip"
    $zip=[IO.Compression.ZipFile]::Open($package,'Create')
    foreach ($item in @{'customizations.xml'='<root><Workflow WorkflowId="{aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa}"><Category>5</Category><StateCode>1</StateCode></Workflow></root>'; 'environmentvariabledefinitions/a/environmentvariabledefinition.xml'='<environmentvariabledefinition schemaname="a"><isrequired>1</isrequired></environmentvariabledefinition>'}.GetEnumerator()) {
        $writer=[IO.StreamWriter]::new($zip.CreateEntry($item.Key).Open())
        $writer.Write($item.Value)
        $writer.Dispose()
    }
    $zip.Dispose()
    $file="$dir/settings.json"
    $validate={ & "$root/Test-DeploymentSettings.ps1" $package 'https://a.crm.dynamics.com' $file -AfterImport }
    '{"EnvironmentVariables":[],"ConnectionReferences":[]}' | Set-Content $file
    Assert-Blocked $validate 'correspond pas'
    '{"EnvironmentVariables":[{"SchemaName":"a","Value":"demo"}],"ConnectionReferences":[]}' | Set-Content $file
    & $validate
    $mockFlow.statecode=0
    Assert-Blocked $validate 'État de flux inattendu'
    $mockFlow.statecode=1
    $mockFlow.resourceid=$null
    Assert-Blocked $validate 'sans ressource'
    function Invoke-RestMethod { @{Value='other'} }
    Assert-Blocked $validate 'différente'
} finally {
    $env:RUNNER_TEMP=$oldTemp
    $env:PROMOTION_APPROVAL=$old
    Remove-Item -LiteralPath $dir -Recurse -Force
}
Write-Host 'Promotion et paramètres OK'
