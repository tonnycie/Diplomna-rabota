# Kapanat "smeseni azbuki": edna bukva ot drugata azbuka v edna duma.
$koren = Split-Path $PSScriptRoot -Parent
$razshireniya = @('*.cs', '*.ts', '*.tsx', '*.css', '*.cshtml', '*.ps1')
$namereni = 0

$latinica = [regex]'[A-Za-z]'
$kirilica = [regex]('[' + [char]0x0400 + '-' + [char]0x04FF + ']')
$dumi = [regex]('[A-Za-z' + [char]0x0400 + '-' + [char]0x04FF + '_]+')

$faylove = Get-ChildItem -Path $koren -Recurse -Include $razshireniya -File |
    Where-Object { $_.FullName -notmatch '\\(bin|obj|node_modules|dist|\.git)\\' }

foreach ($fayl in $faylove) {
    $tekst = [IO.File]::ReadAllText($fayl.FullName, [Text.Encoding]::UTF8)
    $redove = $tekst -split "`n"

    for ($i = 0; $i -lt $redove.Length; $i++) {
        # Escape posledovatelnostite ne sa bukvi: "\nRed" v niz e nov red +
        # "Red", ne duma "nRed". Mahat se predi tarseneto, za da ne gi broi.
        $red = $redove[$i] -replace '\\[ntr]', ' '

        foreach ($sreshtnato in $dumi.Matches($red)) {
            $d = $sreshtnato.Value

            if ($latinica.IsMatch($d) -and $kirilica.IsMatch($d)) {
                Write-Host ($fayl.FullName.Substring($koren.Length + 1) + ':' + ($i + 1) + ': ' + $d)
                $namereni++
            }
        }
    }
}

Write-Host ('smeseni: ' + $namereni)
