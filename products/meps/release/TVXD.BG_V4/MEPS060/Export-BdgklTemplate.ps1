param(
    [Parameter(Mandatory)][string] $Template,
    [Parameter(Mandatory)][string] $Csv,
    [Parameter(Mandatory)][string] $Output
)

$ErrorActionPreference = 'Stop'
$destination = [IO.Path]::GetFullPath($Output)
if ([IO.Path]::GetExtension($destination) -ne '.xlsx' -or (Test-Path -LiteralPath $destination)) {
    throw 'Chọn tên XLSX mới.'
}
$rows = @(Import-Csv -LiteralPath $Csv -Encoding UTF8)
if (!$rows.Count -or !($rows[0].PSObject.Properties.Name -contains 'BDGKL_ROW')) {
    throw 'Bảng trung gian thiếu dữ liệu BDGKL.'
}
$catalog = @{}
foreach ($line in Get-Content -LiteralPath (Join-Path $PSScriptRoot 'BDGKL_DANH_MUC_PVC.tsv') -Encoding UTF8) {
    if (!$line -or $line.StartsWith('#')) { continue }
    $fields = $line.Split([char]9)
    if ($fields.Count -ne 4 -or !$fields[0] -or $catalog.ContainsKey($fields[0]) -or
        $fields[1] -cnotmatch '^D[1-9][0-9]*$' -or $fields[2] -notmatch '^[0-9]+$' -or [int]$fields[2] -lt 10) {
        throw 'Danh mục dây–ống sai định dạng.'
    }
    $catalog.Add($fields[0], $fields[1])
}
if (!$catalog.Count) { throw 'Danh mục dây–ống trống.' }
$pipeSizes = @($catalog.Values)
$actualByRow = @{}
$staging = Join-Path ([IO.Path]::GetDirectoryName($destination)) ("bdgkl-" + [guid]::NewGuid().ToString('N') + '.xlsx')
$excel = $null
$book = $null
try {
    $source = [IO.File]::Open($Template, 'Open', 'Read', 'ReadWrite')
    try {
        $copy = [IO.File]::Create($staging)
        try { $source.CopyTo($copy) } finally { $copy.Dispose() }
    } finally { $source.Dispose() }

    $excel = New-Object -ComObject Excel.Application
    $excel.DisplayAlerts = $false
    $excel.AskToUpdateLinks = $false
    $excel.AutomationSecurity = 3
    $book = $excel.Workbooks.Open($staging, 0, $false)
    $sheet = $book.Worksheets.Item('BDGKL')
    $seen = [Collections.Generic.HashSet[int]]::new()
    foreach ($r in $rows) {
        $n = 0
        $horizontal = 0.0
        if (![int]::TryParse($r.BDGKL_ROW, [ref]$n) -or $n -lt 12 -or !$seen.Add($n) -or
            ![double]::TryParse($r.F, [Globalization.NumberStyles]::AllowDecimalPoint,
                [Globalization.CultureInfo]::InvariantCulture, [ref]$horizontal) -or
            [double]::IsInfinity($horizontal)) {
            throw "Dòng BDGKL hoặc chiều dài ngang không hợp lệ ($($r.BDGKL_ROW))."
        }
        $start = $sheet.Range("C$n")
        $end = $sheet.Range("D$n")
        $length = $sheet.Range("F$n")
        $wire = $sheet.Range("O$n")
        if ([string]$start.Value2 -cne $r.C -or [string]$end.Value2 -cne $r.D -or $length.HasFormula -or $wire.HasFormula) {
            throw "Dòng $n không khớp điểm đầu/cuối hoặc ô nhập của mẫu."
        }
        $actual = if ($r.ACTUAL_DUCT) { [string]$r.ACTUAL_DUCT } else { [string]$r.U }
        $isOverride = ($r.PIPE_SOURCE -eq 'OVERRIDE' -or $r.PIPE_SOURCE -eq 'ROUTE_OVERRIDE')
        if ($r.PIPE_SPEC_KEY -and (!$catalog.ContainsKey($r.PIPE_SPEC_KEY) -or
                (!$isOverride -and $catalog[$r.PIPE_SPEC_KEY] -cne $actual))) {
            throw "Dòng $n có cỡ ống không khớp mã quy cách trong danh mục."
        }
        if ($actual -and $pipeSizes -cnotcontains $actual) {
            throw "Dòng $n có cỡ ống ngoài danh mục."
        }
        if (($r.O -and !$actual) -or (!$r.O -and $actual)) {
            throw "Dòng $n có quy cách dây/ống chưa nhất quán."
        }
        $actualByRow[$n] = $actual
        if ($length.Value2 -ne $horizontal) { $length.Value2 = $horizontal }
        if ($r.O) {
            if ($r.O -notmatch '^\d+x\d+(\.\d+)?(\+E\d+(\.\d+)?)?$') { throw "Mã dây không hợp lệ ở dòng $n." }
            if ([string]$wire.Value2 -cne $r.O) { $wire.Formula = [string]$r.O }
        } else {
            $wire.ClearContents() | Out-Null
        }
    }
    $sheet.Calculate()
    foreach ($r in $rows) {
        $n = [int]$r.BDGKL_ROW
        $actual = $actualByRow[$n]
        $duct = $sheet.Range("U$n")
        if ($actual -and [string]$duct.Value2 -cne $actual) {
            $duct.Formula = [string]$actual
        }
    }
    $sheet.Calculate()
    $book.SaveCopyAs($destination)
    "Đã xuất $($rows.Count) dòng đối chiếu: $destination"
} finally {
    if ($null -ne $book) { $book.Close($false) }
    if ($null -ne $excel) {
        $excel.Quit()
        [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($excel)
    }
    if (Test-Path -LiteralPath $staging) { Remove-Item -LiteralPath $staging }
}
