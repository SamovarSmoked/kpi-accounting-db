# Посібник з адаптації `kpi-system` під підприємство

Посібник призначений для **технічного спеціаліста**, який розгортає або супроводжує `kpi-system` на конкретному виробництві.

## 1. Архітектура: Stable Kernel + Policies + FactoryProfile

`kpi-system` побудовано за принципом **стабільного ядра** з **типізованими C#-політиками** та **профілем підприємства (`FactoryProfile`)**:

- **Stable Kernel** (`scan_events`, `pallets`, `ShiftBoardCache`, SignalR, RBAC, транзакційний `INSERT` у БД перед оновленням RAM) залишається незмінним для всіх інсталяцій.
- **Policies** (`src/KpiSystem.Domain/Policies/`) інкапсулюють змінні бізнес-правила (оплата, робочий час, доля браку, рух палет, валідація сканів).
- **FactoryProfile** визначає активний пресет, вибрані політики та функціональні прапорці на рівні запуску API.

### Чому немає перемикачів політик у UI адміна цеху
Адміністратор цеху працює з людьми, операціями, палетами й маршрутами, але **не змінює формули оплати чи антифрод-політики в UI**. Поточний профіль у `/admin` (`GET /api/factory/profile`) доступний лише для читання: це запобігає випадковій зміні розрахунку КПІ під час зміни, робить поведінку системи відтворюваною в Git і виключає потребу підтримувати «100 форків» або повільні JS/Lua-рушії формул у рантаймі.

## 2. Вбудовані пресети (`FactoryPresets`)

| Пресет | `PayPolicy` | `ShiftTimePolicy` | `DefectPolicy` | `PalletFlowPolicy` | `ScanRulePolicy` | `EnableRework` | `AllowPartialPalletScans` | `RequireDefectReason` | `EnablePersonalCheckIn` | `EnableShopDowntime` | `EnableScanReversal` |
| --- | --- | --- | --- | --- | --- | :---: | :---: | :---: | :---: | :---: | :---: |
| `StandardConveyor` | `standard` | `global_shift` | `scrap_only` | `single_scan` | `standard` | `false` | `false` | `false` | `false` | `true` | `true` |
| `LongBatchAssembly` | `standard` | `personal_attendance` | `rework_queue` | `partial_batch` | `standard` | `true` | `true` | `false` | `true` | `true` | `true` |
| `SerializedQc` | `progressive_tier` | `global_shift` | `rework_queue` | `single_scan` | `standard` | `true` | `false` | `true` | `false` | `true` | `true` |

Невідоме або порожнє значення пресету автоматично повертає `StandardConveyor`.

## 3. Вибір пресету та перевизначення прапорців

### Через змінну середовища
```powershell
$env:KPI_FACTORY_PRESET = "LongBatchAssembly"
```
`KPI_FACTORY_PRESET` має пріоритет над `FactoryProfile:Preset` у конфігурації.

### Через `src/KpiSystem.Api/appsettings.json`
Будь-яку політику чи прапорець можна точково перевизначити поверх базового пресету:

```json
{
  "FactoryProfile": {
    "Preset": "StandardConveyor",
    "PayPolicy": "progressive_tier",
    "ShiftTimePolicy": "personal_attendance",
    "DefectPolicy": "rework_queue",
    "PalletFlowPolicy": "partial_batch",
    "ScanRulePolicy": "standard",
    "EnableRework": true,
    "AllowPartialPalletScans": true,
    "RequireDefectReason": true,
    "EnablePersonalCheckIn": true,
    "EnableShopDowntime": true,
    "EnableScanReversal": true
  },
  "Webhooks": {
    "Endpoints": [
      "https://erp.example.local/hooks/kpi"
    ]
  }
}
```

Перевірити фактично завантажений профіль можна через `GET /api/factory/profile`. Якщо вказано неіснуючий ключ політики, API завершує старт помилкою `InvalidOperationException` зі списком доступних ключів (`fail-fast`).

## 4. Інтерфейси політик (`src/KpiSystem.Domain/Policies/`)

| Інтерфейс | Вбудовані ключі | Метод(и) | Призначення |
| --- | --- | --- | --- |
| `IKpiPayPolicy` | `standard`, `progressive_tier` | `CalculateMultiplier(...)`, `CalculateShiftPay(...)` | Розрахунок коефіцієнта КПІ та нарахування за зміну (`decimal`) |
| `IShiftTimePolicy` | `global_shift`, `personal_attendance` | `CalculateShiftHours(...)` | Обчислення відпрацьованих годин (глобальний старт зміни або персональний check-in/out) |
| `IDefectDispositionPolicy` | `scrap_only`, `rework_queue` | `Evaluate(...)` | Маршрутизація браку у безповоротне списання (`scrap`) або в чергу доопрацювання (`rework_queue`) і перевірка обов'язковості причини |
| `IPalletFlowPolicy` | `single_scan`, `partial_batch` | `Evaluate(...)` | Правила закриття етапу: уся палета одним сканом або часткове приймання з залишком |
| `IScanRulePolicy` | `standard` | `Validate(ScanRuleContext)` | Перевірка допустимості скану (активність працівника/операції, коректність кількостей, код причини браку) |

## 5. Рецепт: додавання власної політики

1. Створіть **1 новий клас** у `src/KpiSystem.Domain/Policies/Custom/` без коментарів, реалізувавши потрібний інтерфейс (наприклад, `IKpiPayPolicy` з `public string PolicyName => "night_bonus_pay";`).
2. Зареєструйте клас у `src/KpiSystem.Domain/Policies/Custom/CustomPolicyRegistration.cs`:
   ```csharp
   namespace KpiSystem.Domain.Policies.Custom;

   public static class CustomPolicyRegistration
   {
       public static void Register(FactoryPolicyRegistry registry)
       {
           registry.RegisterPayPolicy(new NightBonusPayPolicy());
       }
   }
   ```
3. Вкажіть ключ у `src/KpiSystem.Api/appsettings.json`:
   ```json
   "FactoryProfile": {
     "Preset": "StandardConveyor",
     "PayPolicy": "night_bonus_pay"
   }
   ```
4. Додайте unit-тест у `tests/KpiSystem.UnitTests/` та запустіть перевірку:
   ```powershell
   dotnet test tests/KpiSystem.UnitTests/KpiSystem.UnitTests.csproj
   ```
5. Перевірте `GET /api/factory/profile` після перезапуску API.

## 6. Операційні модулі реального цеху

| Функція | Прапорець | Ендпоінти | Поведінка |
| --- | --- | --- | --- |
| **Сторнування скану** (`Scan Reversal`) | `EnableScanReversal` | `GET /api/scans/recent`, `POST /api/scans/{id}/reverse` | Додає компенсуючий запис `event_type = 'reversal'` (оригінал не видаляється), захищено `uq_scan_events_single_reversal`, оновлює RAM-кеш і шле подію `ScanReversed` |
| **Персональний табель** (`Check-in / Check-out`) | `EnablePersonalCheckIn` | `GET /api/attendance/shift`, `POST /api/attendance/check-in`, `POST /api/attendance/check-out` | Записує фактичний вхід/вихід у `employee_shift_attendance`; використовується політикою `personal_attendance` |
| **Простої цеху** (`Andon Downtime`) | `EnableShopDowntime` | `GET /api/downtime/active`, `GET /api/downtime/shift`, `POST /api/downtime/start`, `POST /api/downtime/{id}/stop` | Фіксує простої в `shop_downtime_logs` (`NO_MATERIAL`, `EQUIPMENT_FAILURE`, `POWER_OUTAGE`, `CHANGEOVER`), транслює `FactoryUpdated` через SignalR і події `DowntimeStarted` / `DowntimeStopped` |
| **Черга доопрацювання** (`Rework Queue`) | `EnableRework` | `GET /api/rework/queue`, `POST /api/rework/{id}/resolve` | При політиці `rework_queue` брак потрапляє в `rework_queue` зі статусом `pending`, а майстер переводить його в `reworked` або `scrapped` |
| **Часткові скани** (`Partial Scans`) | `AllowPartialPalletScans` | `POST /api/scans` (`GoodQty`) | Дозволяє здати частину палети (з політикою `partial_batch`), залишаючи залишок доступним для наступного скану |
| **Коди причин браку** (`Defect Reason Codes`) | `RequireDefectReason` | `POST /api/scans` (`DefectReasonCode`) | Вимагає код причини при `DefectQty > 0`; у кіоску передбачено `MATERIAL`, `EQUIPMENT`, `ASSEMBLY`, `OTHER` |
| **Вихідні вебхуки** (`Webhooks`) | `Webhooks:Endpoints` | Події `ScanRecorded`, `ScanReversed`, `DowntimeStarted`, `DowntimeStopped` | При непорожньому масиві `Webhooks:Endpoints` вмикається `WebhookEventDispatcher` (`POST` JSON, таймаут `3 с`, без блокування цеху при збої приймача); інакше працює `NoOpDomainEventDispatcher` |

## 7. Обов'язкові інваріанти

- **`append-only` для `scan_events`:** жодних `DELETE` чи перезаписів минулих сканів — виправлення виконується лише новим записом `reversal`.
- **Точна арифметика:** гроші, кількості, норми та коефіцієнти — виключно `decimal` у C# і `NUMERIC` у PostgreSQL.
- **Порядок запису `DB → RAM`:** спочатку успішний `INSERT`/коміт у PostgreSQL, лише потім оновлення `ShiftBoardCache` і відправка SignalR/webhook-подій.
- **Нуль коментарів:** жодних `//`, `/* */`, `--`, `#` у C#, SQL, TS/TSX та PowerShell-скриптах.
