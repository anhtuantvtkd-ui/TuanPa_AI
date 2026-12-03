# Native Excel regression on a synthetic two-segment workbook.
param([Parameter(Mandatory)][string]$Directory)
$ErrorActionPreference = 'Stop'
$export = Join-Path $PSScriptRoot '../release/TVXD.BG_V4/MEPS060/Export-BdgklTemplate.ps1'
$dir = New-Item -ItemType Directory -Path (Join-Path $Directory ([guid]::NewGuid()))
$template = Join-Path $dir 'fixture.xlsx'
$csv = Join-Path $dir 'scan.csv'
$excel = New-Object -ComObject Excel.Application
$excel.DisplayAlerts = $false
try {
    $book = $excel.Workbooks.Add(-4167)
    $s = $book.Sheets.Item(1)
    $s.Name = 'BDGKL'
    $s.Range('V4').Value2 = '2x1.5'
    $s.Range('AC11').Value2 = 'D16'
    $data = foreach ($n in 12..13) {
        $r = [ordered]@{BDGKL_ROW=$n;C='HSQ';D="QUAT$n";E='TRAN';F='3.5';G=4;H='1.2';I=4;J='2.8';K=0;L=2;M='0.5';N='6.8';
            O='2x1.5';P=0;Q=0;R=0;S=0;T='6.8';U='D16';V='3.5';W='2.8';X=0;Y=0;Z=0;AA=0;AB=0;AC=0;AD=0;AE=0;AF=0;AG=0;
            FLOOR='T1';ROOM='P1';CIRCUIT='L1';TEMPLATE_F='3.5';AH='REVIEW_MAPPED_DATA'}
        foreach ($col in @('C','D','O','U')) { $s.Range("$col$n").Value2 = [string]$r[$col] }
        foreach ($col in @('F','G','H','I','K','L','P','Q','R','S','Z','AA','AB','AC','AD','AE','AF','AG')) {
            $s.Range("$col$n").Value2 = [double]::Parse([string]$r[$col],[cultureinfo]::InvariantCulture)
        }
        foreach ($pair in @{J="=G$n-H$n+K$n";M="=L$n*0.25";N="=F$n+J$n+M$n";T="=N$n";V="=F$n";W="=J$n";X="=F$n-V$n";Y="=J$n-W$n"}.GetEnumerator()) {
            $s.Range("$($pair.Key)$n").Formula = $pair.Value
        }
        [pscustomobject]$r
    }
    $s.Range('G12').Formula = '=2+2'
    $s.Range('F13').Formula = '=F12'
    $s.Range('U12').Formula = '=AC11'
    $data[0] | Add-Member ACTUAL_DUCT 'D16'
    $data[0].U = 'stale'
    $book.SaveAs($template,51)
    $book.Close($false)
    $data | Export-Csv $csv -NoTypeInformation -Encoding UTF8
    $hash = (Get-FileHash $template).Hash
    $part = Join-Path $dir 'part.xlsx'
    & $export -Template $template -Csv $csv -Output $part -ApprovedRows 12
    $b = $excel.Workbooks.Open($part,0,$true)
    $s = $b.Sheets.Item('BDGKL')
    if ($s.Range('A1').Text -notmatch '1/2' -or $s.Range('N12').Value2 -ne 6.8 -or
        $s.Range('Y12').Value2 -ne 0 -or $null -ne $s.Range('N13').Value2) { throw 'Partial output incorrect.' }
    $b.Close($false)
    $full = Join-Path $dir 'full.xlsx'
    & $export -Template $template -Csv $csv -Output $full -ApprovedRows 12,13
    $b = $excel.Workbooks.Open($full,0,$true)
    if ($b.Sheets.Item('BDGKL').Range('F13').Formula -ne '=F12' -or $b.Sheets.Item('BDGKL').Range('N13').Value2 -ne 6.8) { throw 'Full output incorrect.' }
    $b.Close($false)
    $bad = Join-Path $dir 'bad.xlsx'
    $failed = $false
    try { & $export -Template $template -Csv $csv -Output $bad -ApprovedRows 13 } catch { $failed = $_.Exception.Message -match 'phụ thuộc' }
    if (!$failed -or (Test-Path $bad) -or (Get-FileHash $template).Hash -ne $hash) { throw 'Failed dependency or source integrity check.' }
    $data[0] | Add-Member SOURCE_NOTE 'INPUT_HEIGHT_OVERRIDE'
    $data[0].G='4.2'; $data[0].J='3'; $data[0].W='3'; $data[0].N='7'; $data[0].T='7'
    $data | Export-Csv $csv -NoTypeInformation -Encoding UTF8
    $override = Join-Path $dir 'override.xlsx'
    & $export -Template $template -Csv $csv -Output $override -ApprovedRows 12,13
    $b = $excel.Workbooks.Open($override,0,$true)
    if ($b.Sheets.Item('BDGKL').Range('N12').Value2 -ne 7 -or !$b.Sheets.Item('BDGKL').Range('G12').HasFormula) { throw 'Height override incorrect.' }
    $b.Sheets.Item('BDGKL_INPUT').Range('G12').ClearContents()
    if ($b.Sheets.Item('BDGKL').Range('G12').Value2 -ne 4) { throw 'Template fallback lost.' }
    $b.Close($false)
    # Exercise Excel range semantics using the same dependency validator as the export.
    $ast = [Management.Automation.Language.Parser]::ParseFile((Get-Item $export).FullName,[ref]$null,[ref]$null)
    $fn = $ast.Find({param($node) $node -is [Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -eq 'CheckPrecedents'},$true)
    . ([scriptblock]::Create($fn.Extent.Text))
    $b = $excel.Workbooks.Open($template,0,$true)
    $s = $b.Sheets.Item('BDGKL')
    $chosen = @{12=$true;14=$true;15=$true}
    $s.Range('F15').Formula = '=SUM(F12:F14)'
    $failed = $false
    try { CheckPrecedents $s.Range('F15') $chosen @(12,13,14,15) } catch { $failed = $_.Exception.Message -match 'phụ thuộc 13' }
    if (!$failed) { throw 'Missing middle row in F range.' }
    $s.Range('F15').Formula = '=AF13'
    CheckPrecedents $s.Range('F15') $chosen @(12,13,14,15)
    $b.Close($false)
    'PASS partial, full, dependency range and column boundary, actual duct, source integrity, height override and formula fallback'
} finally { $excel.Quit() }
