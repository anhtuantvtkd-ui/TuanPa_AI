param(
    [Parameter(Mandatory)][string] $Template,
    [Parameter(Mandatory)][string] $Csv,
    [Parameter(Mandatory)][string] $Output,
    [switch] $Review,
    [int[]] $ApprovedRows
)
$ErrorActionPreference = 'Stop'
function Number($value, $field) {
    $n = 0.0
    if (![double]::TryParse([string]$value, [Globalization.NumberStyles]::AllowDecimalPoint,
        [Globalization.CultureInfo]::InvariantCulture, [ref]$n) -or $n -lt 0 -or [double]::IsInfinity($n) -or [double]::IsNaN($n)) {
        throw "Thiếu hoặc sai số tại $field."
    }
    return $n
}
function VerifyValue($cell, $expected) {
    $v = $cell.Value2
    if ($null -eq $v -or $v -isnot [double] -or [Math]::Abs($v - $expected) -gt 0.00001) {
        throw "Ô $($cell.Address()) khác số liệu quét ($expected). Kiểm tra công thức, cao độ, đầu chờ và ống chung."
    }
}
function SetOverride($cell, $expected, $col, $row) {
    if (!$cell.HasFormula) { $cell.Value2 = $expected; return }
    if (!$script:overrideSheet) {
        if (@($book.Worksheets | ForEach-Object { $_.Name }) -contains 'BDGKL_INPUT') { throw 'Chọn lại mẫu gốc trước khi áp dụng quy cách riêng.' }
        $script:overrideSheet = $book.Worksheets.Add()
        $script:overrideSheet.Name = 'BDGKL_INPUT'
        $script:overrideSheet.Range('A1').Value2 = 'Giá trị riêng đã duyệt. Số dòng / cột trùng với BDGKL. Xóa giá trị để dùng lại công thức ban đầu.'
        $sheet.Activate()
    }
    $reference = "BDGKL_INPUT!$col$row"
    $initial = $cell.Formula.Substring(1)
    if ($expected -is [string]) { $script:overrideSheet.Range("$col$row").Value2 = [string]$expected } else { $script:overrideSheet.Range("$col$row").Value2 = [double]$expected }
    $cell.Formula = "=IF(ISBLANK($reference),$initial,$reference)"
}
function ActualDuct($row) {
    if ($row.ACTUAL_DUCT) { return [string]$row.ACTUAL_DUCT }
    return [string]$row.U
}
function CheckPrecedents($cell, $approved, $details) {
    $expr = $cell.Formula.Substring(1)
    if ($expr -match '^[\d. +*/()-]+$') { return }
    # Indirect, named and external references cannot be traced reliably in a partial workbook.
    $tokens = $expr -replace '(?i)\b(?:SUM|AVERAGE|MIN|MAX)\s*(?=\()','' -replace '(?i)\$?[A-Z]{1,3}\$?\d+',''
    if ($tokens -notmatch '^[\d. ,:+*/()-]*$') { throw "Cần duyệt toàn phạm vi để kiểm chứng công thức $($cell.Address())." }
    foreach ($area in $cell.DirectPrecedents.Areas) {
        if ($area.Column -gt 6 -or $area.Column + $area.Columns.Count -le 6) { continue }
        foreach ($i in $details) {
            if ($i -ge $area.Row -and $i -lt $area.Row + $area.Rows.Count -and !$approved.ContainsKey([int]$i)) {
                throw "Duyệt kèm dòng F phụ thuộc $i của ô $($cell.Address())."
            }
        }
    }
}
function SetNumber($cell, $expected) {
    if (!$cell.HasFormula) { $cell.Value2 = [double]$expected }
}

$destination = [IO.Path]::GetFullPath($Output)
if ([IO.Path]::GetExtension($destination) -ne '.xlsx' -or (Test-Path -LiteralPath $destination)) { throw 'Chọn tên XLSX mới.' }
$all = @(Import-Csv -LiteralPath $Csv -Encoding UTF8)
if (!$all.Count) { throw 'CSV không có dòng.' }
$byId = @{}
$view = foreach ($r in $all) {
    $id = 0
    if (![int]::TryParse($r.BDGKL_ROW,[ref]$id) -or $id -lt 12 -or $byId.ContainsKey($id)) { throw 'Số dòng sai hoặc trùng.' }
    $byId[$id] = $r
    [pscustomobject][ordered]@{ Tầng=$r.FLOOR; Phòng=$r.ROOM; Lộ=$r.CIRCUIT; Từ=$r.C; Đến=$r.D;
        'CAD (m)'=$r.F; 'Mẫu (m)'=$r.TEMPLATE_F; 'Chênh (m)'=$r.DELTA_F; Dây=$r.O; Ống=(ActualDuct $r);
        'Kết quả quét'=$r.AH; 'Hướng'=$r.E; 'Sàn–trần (m)'=$r.G; 'Cao độ đầu (m)'=$r.H; 'Cao độ cuối (m)'=$r.I; 'Căn cứ'=$r.SOURCE_NOTE; 'Đứng thêm (m)'=$r.K; 'Đầu chờ'=$r.L;
        'Chung ngang (m)'=$r.V; 'Chung đứng (m)'=$r.W; 'Nguồn CAD'=$r.MODEL_HANDLES; Dòng=$id }
}
if ($Review -or !$ApprovedRows) {
    $selected = @($view | Out-GridView -Title 'Lọc tầng/phòng/lộ. Chọn các dòng đã kiểm tra (Ctrl/Shift), nhấn OK để xuất.' -OutputMode Multiple)
    if (!$selected.Count) { return }
    $ApprovedRows = @($selected | ForEach-Object { $_.Dòng })
}
if (!$ApprovedRows) { throw 'Cần duyệt phạm vi bằng -Review hoặc -ApprovedRows.' }
$approved = @{}
foreach ($id in $ApprovedRows) {
    if (!$byId.ContainsKey($id) -or $approved.ContainsKey($id)) { throw "Dòng duyệt sai hoặc trùng: $id" }
    $approved[$id] = $byId[$id]
}
$catalog = @{}
foreach ($line in Get-Content (Join-Path $PSScriptRoot 'BDGKL_DANH_MUC_PVC.tsv') -Encoding UTF8) {
    if (!$line -or $line.StartsWith('#')) { continue }
    $fields = $line.Split([char]9)
    if ($fields.Count -ne 4 -or $catalog.ContainsKey($fields[0])) { throw 'Danh mục dây–ống sai.' }
    $catalog[$fields[0]] = $fields[1]
}
$modes = @{TRAN='TRẦN';SAN='SÀN';TUONG='TƯỜNG'}
$staging = Join-Path ([IO.Path]::GetDirectoryName($destination)) ('bdgkl-' + [guid]::NewGuid() + '.xlsx')
$script:overrideSheet = $null
$excel = $book = $partial = $null
try {
    $excel = New-Object -ComObject Excel.Application
    $excel.DisplayAlerts = $false
    $excel.AutomationSecurity = 3
    $book = $excel.Workbooks.Open([IO.Path]::GetFullPath($Template),0,$true)
    if ($book.FileFormat -ne 51) { throw 'Chọn workbook XLSX chuẩn.' }
    $excel.CalculateFull()
    $sheet = $book.Worksheets.Item('BDGKL')
    $sheet.Activate()
    $last = $sheet.UsedRange.Row + $sheet.UsedRange.Rows.Count - 1
    $ends = $sheet.Range("C1:D$last").Value2
    $details = @(for ($i=12; $i -le $last; $i++) { if ($ends[$i,1] -and $ends[$i,2]) { $i } })
    $referenceF = $sheet.Range("F1:F$last").Value2
    foreach ($n in ($approved.Keys | Sort-Object)) {
        $r = $approved[$n]
        if ($n -notin $details -or $ends[$n,1] -cne $r.C -or $ends[$n,2] -cne $r.D) { throw "Sai điểm đầu/cuối dòng $n." }
        if (!$modes.ContainsKey([string]$r.E) -or $r.AH -notin @('REVIEW_MAPPED_DATA','CHECK_PLAN_VS_TEMPLATE','CHECK_TEMPLATE_PRESET','REVIEW_ZERO_PLAN')) { throw "Cần xử lý hướng hoặc preset dòng $n ($($r.AH))." }
        if (($referenceF[$n,1]) -isnot [double] -or [Math]::Abs(($referenceF[$n,1]) - (Number $r.TEMPLATE_F "F mẫu dòng $n")) -gt 0.00001) { throw "F mẫu đã đổi ở dòng $n." }
        $fCell = $sheet.Range("F$n")
        if ($fCell.HasFormula -and $approved.Count -lt $details.Count) {
            CheckPrecedents $fCell $approved $details
        }
        $wire = $sheet.Range("O$n")
        $duct = ActualDuct $r
        if (!$r.O -or !$duct -or $r.O -cnotin @($sheet.Range('R4:V4').Value2 | ForEach-Object { $_ }) -or
            $duct -cnotin @($sheet.Range('Z11:AC11').Value2 | ForEach-Object { $_ }) -or
            ($r.PIPE_SPEC_KEY -and $catalog[$r.PIPE_SPEC_KEY] -cne $duct)) { throw "Dây hoặc ống chưa khớp danh mục ở dòng $n." }
        if ($wire.HasFormula -or $sheet.Range("E$n").HasFormula) { throw "Sai ô nhập ở dòng $n." }
        $sheet.Range("E$n").Value2 = [string]$modes[$r.E]
        $wire.Value2 = [string]$r.O
        foreach ($col in @('F','K','L','V','W')) {
            $v = Number $r.$col "$col$n"
            if ($col -eq 'L' -and $v -ne [Math]::Floor($v)) { throw "Số đầu chờ phải nguyên ở dòng $n." }
            SetNumber $sheet.Range("$col$n") $v
        }
        $u = $sheet.Range("U$n")
        if (!$u.HasFormula -and $u.Value2 -cne $duct) { $u.Value2 = [string]$duct }
    }
    $excel.CalculateFull()
    foreach ($n in ($approved.Keys | Sort-Object)) {
        $r = $approved[$n]
        if ($r.SOURCE_NOTE -match '(?:^| \| )INPUT_HEIGHT_OVERRIDE(?: \||$)') {
            foreach ($col in @('G','H','I')) {
                $cell = $sheet.Range("$col$n")
                $v = Number $r.$col "$col$n"
                if ($cell.Value2 -ne $v) { SetOverride $cell $v $col $n }
            }
        }
        if ($r.SOURCE_NOTE -match '(?:^| \| )INPUT_SHARED_OVERRIDE(?: \||$)') {
            foreach ($col in @('V','W')) {
                $cell = $sheet.Range("$col$n")
                $v = Number $r.$col "$col$n"
                if ($cell.Value2 -ne $v) { SetOverride $cell $v $col $n }
            }
        }
        $u = $sheet.Range("U$n")
        if ($u.HasFormula -and $u.Value2 -cne (ActualDuct $r) -and $r.PIPE_SOURCE -in @('DWG_DEFAULT','ROUTE_OVERRIDE','OVERRIDE')) {
            SetOverride $u (ActualDuct $r) U $n
        }
    }
    $excel.CalculateFull()
    foreach ($n in ($approved.Keys | Sort-Object)) {
        $r = $approved[$n]
        if ([string]$sheet.Range("U$n").Value2 -cne (ActualDuct $r)) { throw "Cỡ ống dòng $n không nhất quán." }
        foreach ($col in @('F','K','L','V','W','G','H','I','J','M','N','P','Q','R','S','T','X','Y')) {
            VerifyValue $sheet.Range("$col$n") (Number $r.$col "$col$n")
        }
    }
    foreach ($n in $approved.Keys) {
        $r = $approved[$n]
        $duct = ActualDuct $r
        $horizontal = Number $r.X "X$n"
        $vertical = Number $r.Y "Y$n"
        foreach ($index in 26..33) {
            $quantity = 0.0
            if ($sheet.Cells.Item(11,$index).Value2 -ceq $duct) {
                if ($index -le 29) {
                    $quantity = $vertical
                    if ($r.E -eq 'TUONG') { $quantity += $horizontal }
                } elseif ($r.E -ne 'TUONG') { $quantity = $horizontal }
            }
            VerifyValue $sheet.Cells.Item($n,$index) $quantity
        }
    }
    if ($approved.Count -eq $details.Count) {
        $book.SaveCopyAs($staging)
    } else {
        # A partial report contains only approved detail rows. Never publish cached whole-project totals.
        $partial = $excel.Workbooks.Add(-4167)
        $out = $partial.Worksheets.Item(1)
        $out.Name = 'BDGKL'
        $header = $sheet.Range('A1:AH11')
        $header.Copy()
        $out.Range('A1').PasteSpecial(-4163)
        $out.Range('A1').PasteSpecial(8)
        $out.Range('A1').PasteSpecial(-4122)
        $out.Range('A1').Formula = "BDGKL – PHẦN ĐÃ DUYỆT ($($approved.Count)/$($details.Count) dòng)"
        $out.Range('A2').Value2 = 'Bản trích giá trị theo phạm vi đã duyệt. Cột A ghi số dòng trong mẫu.'
        $dest = 12
        foreach ($n in ($approved.Keys | Sort-Object)) {
            $src = $sheet.Range("A${n}:AH${n}")
            $target = $out.Range("A${dest}:AH${dest}")
            $values = $src.Value2
            for ($j=3; $j -le $values.GetLength(1); $j++) {
                $value = $values[1,$j]
                if ($null -eq $value) { continue }
                if ($value -is [string]) { $out.Cells.Item($dest,$j).Formula = "'" + $value }
                else { $out.Cells.Item($dest,$j) = $value }
            }
            $out.Range("A$dest").Value2 = [double]$n
            $out.Range("B$dest").Formula = "'$($approved[$n].FLOOR) / $($approved[$n].ROOM) / $($approved[$n].CIRCUIT)"
            $dest++
        }
        $out.PageSetup.PrintArea = "A1:AH$($dest-1)"
        $out.Range("F12:AG$($dest-1)").NumberFormat = "0.##"
        $out.PageSetup.Orientation = 2
        $out.PageSetup.Zoom = $false
        $out.PageSetup.FitToPagesWide = 1
        $out.PageSetup.FitToPagesTall = $false
        $partial.SaveAs($staging,51)
        $partial.Close($false)
        $partial = $null
    }
    [IO.File]::Move($staging,$destination)
    "Đã xuất $($approved.Count)/$($details.Count) dòng."
} finally {
    if ($partial) { $partial.Close($false) }
    if ($book) { $book.Close($false) }
    if (Test-Path -LiteralPath $staging) { Remove-Item -LiteralPath $staging }
    if ($excel) { $excel.Quit(); [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($excel) }
}
