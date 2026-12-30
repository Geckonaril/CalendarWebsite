# Gösterim için örnek bir hesap ve bu haftaya yayılan etkinlikler oluşturur.
# API açıkken çalıştırılır; parola sorulur ve hiçbir yere yazılmaz.
#
#   powershell -ExecutionPolicy Bypass -File scripts/demo-data.ps1
#
# Hesap zaten varsa ona giriş yapılır; içinde etkinlik varsa dokunulmaz.

param(
    [string]$Email = 'demo@takvim.test',
    [string]$Name = 'Deniz Yılmaz',
    [string]$Api = 'http://localhost:5055',
    [Parameter(Mandatory, HelpMessage = 'Örnek hesabın parolası')]
    [securestring]$Password
)

[Console]::OutputEncoding = [Text.Encoding]::UTF8
$ErrorActionPreference = 'Stop'

$script:token = $null

# PowerShell 5.1 metni UTF-8 göndermediği için gövde bayta çevrilir.
function Invoke-Api([string]$Method, [string]$Path, $Body) {
    $request = @{
        Method = $Method
        Uri = "$Api/api$Path"
        ContentType = 'application/json; charset=utf-8'
        Headers = @{}
    }
    if ($script:token) { $request.Headers.Authorization = "Bearer $script:token" }
    if ($Body) {
        $request.Body = [Text.Encoding]::UTF8.GetBytes(($Body | ConvertTo-Json -Depth 5))
    }

    # Değişkene alınmazsa liste tek nesne olarak aktarılır.
    $response = Invoke-RestMethod @request
    $response
}

try {
    Invoke-Api GET '/health/database' | Out-Null
} catch {
    Write-Warning "API'ye ulaşılamadı ($Api). Önce API'yi başlatın: dotnet run --project src/Takvim.Api --launch-profile http"
    exit 1
}

$plain = [Net.NetworkCredential]::new('', $Password).Password

try {
    Invoke-Api POST '/account/register' @{ name = $Name; email = $Email; password = $plain } | Out-Null
    Write-Host "Hesap oluşturuldu: $Email"
} catch {
    Write-Host "Var olan hesap kullanılacak: $Email"
}

try {
    $script:token = (Invoke-Api POST '/account/login' @{ email = $Email; password = $plain }).accessToken
} catch {
    Write-Warning 'Giriş yapılamadı. Hesap varsa onun parolasını girin; yeni parola en az 8 karakter olmalı, büyük ve küçük harf ile rakam içermeli.'
    exit 1
}

$calendars = Invoke-Api GET '/calendars'

if (($calendars | Measure-Object eventCount -Sum).Sum -gt 0) {
    Write-Host 'Bu hesapta zaten etkinlik var; yeni kayıt eklenmedi.'
    exit 0
}

# ---------------------------------------------------------------

$categories = @{}
foreach ($category in (Invoke-Api GET '/categories')) {
    $categories[$category.name] = $category.id
}

$personal = ($calendars | Where-Object isDefault).id
$school = (Invoke-Api POST '/calendars' @{
        name = 'Okul'; colorHex = '#2A8FA8'; description = 'Ders programı ve sınavlar'
    }).id
$work = (Invoke-Api POST '/calendars' @{ name = 'Staj'; colorHex = '#D9713A' }).id

$today = (Get-Date).Date
$monday = $today.AddDays(-(([int]$today.DayOfWeek + 6) % 7))
$term = $monday.AddDays(-28) # haftalık dersler dört hafta önce başlamış olsun
$script:count = 0

function Add-Event {
    param(
        [string]$Title, [datetime]$Start, [int]$Minutes = 60, [int]$Calendar = $personal,
        [string]$Category, [string]$Location, [string]$Description,
        [int[]]$Reminders = @(), [string]$Rule, [int]$AllDays = 0
    )

    # Tüm gün etkinliği, son günden sonraki gece yarısında biter
    $end = if ($AllDays) { $Start.AddDays($AllDays) } else { $Start.AddMinutes($Minutes) }

    Invoke-Api POST '/events' @{
        title = $Title
        startAtUtc = $Start.ToUniversalTime().ToString('o')
        endAtUtc = $end.ToUniversalTime().ToString('o')
        isAllDay = [bool]$AllDays
        calendarId = $Calendar
        categoryId = if ($Category) { $categories[$Category] } else { $null }
        location = $Location
        description = $Description
        reminders = $Reminders
        recurrenceRule = $Rule
    } | Out-Null

    $script:count++
}

$dayCode = @('SU', 'MO', 'TU', 'WE', 'TH', 'FR', 'SA')[[int]$today.DayOfWeek]

Add-Event 'Ağ Tabanlı Teknolojiler' $term.AddDays(3).AddHours(10) 120 $school 'Ders' 'D-204' -Reminders 30 -Rule 'FREQ=WEEKLY;BYDAY=TH'
Add-Event 'Mobil Programlama' $term.AddHours(9) 170 $school 'Ders' 'Lab 2' -Reminders 30 -Rule 'FREQ=WEEKLY;BYDAY=MO,WE'
Add-Event 'Veri Yapıları' $term.AddDays(1).AddHours(13.5) 110 $school 'Ders' 'Amfi 3' -Reminders 15 -Rule 'FREQ=WEEKLY;BYDAY=TU'
Add-Event 'Günlük toplantı' $term.AddHours(8.5) 15 $work 'Toplantı' -Reminders 5 -Rule 'FREQ=WEEKLY;BYDAY=MO,TU,WE,TH,FR'
Add-Event 'Haftalık değerlendirme' $term.AddDays(4).AddHours(15) 60 $work 'İş' 'Toplantı odası 1' -Rule 'FREQ=WEEKLY;INTERVAL=2;BYDAY=FR'
Add-Event 'Proje sunumu provası' $today.AddHours(14) 90 $school 'Ders' 'Kütüphane, 2. kat' 'Slaytları gözden geçir, demo akışını dene.' -Reminders 10, 60
Add-Event 'Kahve molası' $today.AddHours(14.5) 30 $personal 'Kişisel'
Add-Event 'Spor salonu' $today.AddDays(-28).AddHours(18.5) 90 $personal 'Sağlık' -Reminders 30 -Rule "FREQ=WEEKLY;BYDAY=$dayCode"
Add-Event 'Diş randevusu' $today.AddDays(1).AddHours(11) 45 $personal 'Sağlık' 'Merkez Poliklinik' -Reminders 60, 1440
Add-Event 'Sinema' $today.AddDays(2).AddHours(20) 130 $personal 'Kişisel' 'Beyoğlu'
Add-Event "Elif'in doğum günü" $today.AddDays(2) -Category 'Doğum günü' -Reminders 900 -Rule 'FREQ=YEARLY' -AllDays 1
Add-Event 'Aile yemeği' $monday.AddDays(6).AddHours(13) 150 $personal 'Aile' -Rule 'FREQ=MONTHLY;BYDAY=-1SU'
Add-Event 'Ankara gezisi' $today.AddDays(5) -Category 'Seyahat' -AllDays 4
Add-Event 'Kira ödemesi' $today.AddDays(7) -Category 'Kişisel' -Reminders -540 -Rule 'FREQ=MONTHLY' -AllDays 1
Add-Event 'Final haftası' $today.AddDays(10) -Calendar $school -Category 'Ders' -AllDays 5

Write-Host "Örnek takvim hazır: 3 takvim, $script:count etkinlik."
