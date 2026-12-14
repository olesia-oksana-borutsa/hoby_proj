# HobbySpace — кросплатформна платформа для пошуку та розвитку хобі

> Кросплатформна клієнт-серверна освітньо-дозвіллєва система для пошуку, проходження та організації творчих курсів і офлайн-майстер-класів на базі .NET 10, .NET MAUI, ASP.NET Core Web API, MySQL, Leaflet.js та Google Gemini API.

---

## Автор

- **ПІБ**: Боруца Олеся-Оксана Юріївна
- **Група**: ФЕІ-32
- **Керівник**: Каськун Олександр Дмитрович, асистент кафедри системного проектування
- **Дата виконання**: 14.12.2026

---

## Загальна інформація

- **Тип проєкту**: Кросплатформний десктопний і мобільний застосунок із клієнт-серверною архітектурою
- **Мова програмування**: C# (.NET 10), XAML, JavaScript, SQL
- **Фреймворки / Бібліотеки**: .NET MAUI (WinUI 3), ASP.NET Core Web API, Entity Framework Core (Pomelo.EntityFrameworkCore.MySql), Google Gemini API, Leaflet.js, Nominatim API
- **СУБД**: MySQL (`hobby_db`)
- **Репозиторій проєкту**: [https://github.com/olesia-oksana-borutsa/hoby_proj](https://github.com/olesia-oksana-borutsa/hoby_proj)

---

## Опис функціоналу

- **Автентифікація та безпека**: реєстрація й вхід користувачів із криптографічним хешуванням паролів (PBKDF2 / SHA-256 + Salt) та JWT-авторизацією (`Bearer <token>`).
- **Каталог курсів і майстер-класів**: перегляд активностей, миттєвий пошук за назвою та багатопараметрична фільтрація за категорією, рівнем складності, форматом (онлайн/офлайн) і вартістю.
- **Покрокове навчання та гейміфікація**: підписка на курси, застосування знижкових промокодів, виконання покрокових завдань із нарахуванням балів досвіду (XP) та підвищенням рівня.
- **«Мапа крафту»**: автоматичне пряме геокодування адрес студій через Nominatim API та відображення офлайн-майстер-класів на інтерактивній мапі Leaflet.js.
- **«Тося — AI-Порадник хобі»**: діалоговий інтелектуальний помічник на базі Google Gemini API (Structured Outputs) для персонального підбору занять із каталогу.
- **Спільнота та чат із майстрами**: стрічка публікацій із фотографіями, вподобаннями, оцінками й відгуками, публічні профілі авторів та вбудований діалог особистих повідомлень.
- **Конструктор активностей**: створення та редагування власних курсів і майстер-класів із завантаженням обкладинок і медіафайлів.

---

## Опис основних проєктів, класів і файлів

| Компонент / Файл | Призначення |
|------------------|-------------|
| `HobbyPlatform.slnx` | Файл багатопроєктного рішення .NET 10 |
| `HobbyPlatform.Shared/Entities/` | Класи сутностей бази даних (`UserEntity`, `HobbyEntity`, `TaskEntity`, `UserProgressEntity`, `UserProjectEntity`, `DirectMessageEntity` тощо) |
| `HobbyPlatform.Shared/DTOs/` | Об’єкти передачі даних між клієнтом і сервером (`HobbyDetailsDto`, `UserPublicProfileDto`, `CommunityPostDto`, `DirectMessageDto`) |
| `HobbyPlatform.API/Program.cs` | Точка входу сервера: реєстрація EF Core, CORS, JWT, Swagger і конвеєра Middleware |
| `HobbyPlatform.API/Data/AppDbContext.cs` | Контекст бази даних MySQL (підхід Code First) та `DbSeeder.cs` для початкового наповнення |
| `HobbyPlatform.API/Controllers/` | REST-контролери (`AuthController`, `HobbiesController`, `ProgressController`, `PromoCodesController`, `UserProfileController`, `CommunityController`, `AiAdvisorController`, `MediaController`) |
| `HobbyPlatform.Client/MauiProgram.cs` | Точка конфігурації клієнтського застосунку .NET MAUI та DI-контейнера |
| `HobbyPlatform.Client/AppShell.xaml` | Навігаційна оболонка MAUI Shell із верхнім меню вкладок і маршрутизацією |
| `HobbyPlatform.Client/MainPage.xaml` | Головна сторінка каталогу з пошуком і фільтрацією |
| `HobbyPlatform.Client/Views/` | XAML-сторінки деталей курсу, спільноти, профілю автора з чатом, AI-порадника, мапи та особистого кабінету |
| `HobbyPlatform.Client/Services/` | Мережеві сервіси (`HttpClient` із передачею JWT-токена) та геокодування адрес |
| `.github/workflows/cross-platform.yml` | Конвеєр CI/CD у GitHub Actions для перевірки збірки під Ubuntu, Windows, Android, macOS та iOS |

---

## Як запустити проєкт «з нуля»

### 1. Встановлення інструментів

- [.NET 10 SDK](https://dotnet.microsoft.com/) (із робочим навантаженням `.NET Multi-platform App UI development` для Windows)
- [MySQL Server 8.0+](https://dev.mysql.com/downloads/)
- Git

### 2. Клонування репозиторію

```bash
git clone https://github.com/olesia-oksana-borutsa/hoby_proj.git
cd hoby_proj
```

### 3. Налаштування конфіденційних параметрів (User Secrets)

Перейдіть у директорію серверного проєкту `HobbyPlatform.API` та задайте рядок підключення до MySQL, секретний ключ JWT і API-ключ Google Gemini:

```bash
cd HobbyPlatform.API
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Database=hobby_db;User=root;Password=ВАШ_ПАРОЛЬ;"
dotnet user-secrets set "Jwt:Key" "ВАШ_СЕКРЕТНИЙ_КЛЮЧ_МІНІМУМ_32_СИМВОЛИ"
dotnet user-secrets set "Gemini:ApiKey" "ВАШ_API_КЛЮЧ_GOOGLE_GEMINI"
```

### 4. Застосування міграцій бази даних

Переконайтеся, що локальний сервер MySQL запущено, та розгорніть структуру таблиць у базі даних `hobby_db`:

```bash
dotnet ef database update
```

### 5. Збірка та запуск застосунку

Поверніться в кореневу директорію рішення та виконайте збірку:

```bash
cd ..
dotnet build HobbyPlatform.slnx
```

**Варіант А — швидкий запуск через сценарій (Windows):**

Запустіть `Start-HobbySpace.vbs` у корені проєкту. Сервер `HobbyPlatform.API` стартує у фоновому режимі на `http://localhost:5210`, після чого відкриється вікно клієнта HobbySpace.

Для завершення фонового серверного процесу виконайте `Stop-HobbySpace.vbs`.

**Варіант Б — запуск із терміналу:**

```bash
# Термінал 1 — запуск серверного API
dotnet run --project HobbyPlatform.API

# Термінал 2 — запуск клієнтського застосунку для Windows
dotnet run --project HobbyPlatform.Client -f net10.0-windows10.0.19041.0
```

## API приклади

### Реєстрація та авторизація

**POST** `/api/auth/login`

**JSON:**

```json
{
  "email": "olesia@gmail.com",
  "password": "******"
}
```

**Response (200 OK):**

```json
{
  "token": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...",
  "userId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "displayName": "olesia"
}
```

### Каталог та прогрес навчання

- **GET** `/api/hobbies?search=хліб&category=Кулінарія&format=Онлайн` — отримання відфільтрованого списку курсів і майстер-класів.
- **POST** `/api/hobbies/{id}/subscribe` (`Header: Authorization: Bearer <token>`) — оформлення підписки на курс або запис на майстер-клас.
- **POST** `/api/progress/complete-task/{taskId}` (`Header: Authorization: Bearer <token>`) — позначення кроку курсу виконаним та нарахування балів XP.

### AI-Порадник «Тося»

**POST** `/api/aiadvisor/recommend`

**JSON:**

```json
{
  "messages": [
    { "role": "user", "text": "Хочу спокійне творче хобі на вечір" }
  ]
}
```

**Response (200 OK):**

```json
{
  "reply": "Спробуй випічку крафтового хліба на заквасці або писанкарство!",
  "quickReplies": ["Показати курси", "Хочу офлайн у Львові"],
  "recommendedHobbyIds": ["8b2d1f40-12a4-4c9e-9b11-0a2e3f4d5c6b"]
}
```

## Інструкція для користувача

- **Вхід / Реєстрація**: на стартовому екрані створіть новий обліковий запис або увійдіть за електронною поштою та паролем.
- **Каталог**: використовуйте рядок пошуку та фільтри (категорія, складність, формат), додавайте цікаві активності до «Вибраного» .
- **Навчання та XP**: відкрийте картку курсу, за потреби застосуйте промокод зі свого профілю, натисніть **Підписатися на курс** і позначайте виконані кроки для отримання балів XP.
- **Мапа крафту**: перейдіть на вкладку **Мапа крафту**, щоб переглянути маркери офлайн-майстер-класів у Львові та адреси студій.
- **AI-Порадник «Тося»**: пройдіть короткий тест або опишіть свій настрій у чаті, щоб отримати інтерактивні картки рекомендованих занять.
- **Спільнота та конструктор**: діліться фотографіями робіт у розділі **Спільнота**, спілкуйтеся з авторами у приватному чаті та створюйте власні курси чи майстер-класи через кнопку **+ Створити курс/майстерклас** у профілі.

## Скриншоти інтерфейсу

Демонстраційні скриншоти роботи всіх модулів системи наведено у Розділі 4 основної записки курсової роботи (Рис. 4.1 – Рис. 4.18):

- Авторизація та реєстрація користувача
- Особистий кабінет із рівнем, XP та активними промокодами
- Каталог активностей із пошуком, фільтрацією та сторінкою курсу
- Інтерактивна «Мапа крафту» на базі Leaflet.js
- Діалоговий AI-порадник «Тося»
- Стрічка «Спільнота», публічний профіль автора та конструктор курсів

## Можливі проблеми і рішення

| Проблема | Рішення |
|----------|---------|
| Помилка підключення до БД при старті API | Переконатися, що служба MySQL запущена, а рядок `ConnectionStrings:DefaultConnection` коректно задано через `dotnet user-secrets`. |
| Помилка `401 Unauthorized` при запитах клієнта | Перевірити наявність секрету `Jwt:Key` (довжиною не менше 32 символів) у `HobbyPlatform.API` та виконати повторний вхід у клієнті. |
| AI-порадник не повертає відповідь | Перевірити дійсність ключа `Gemini:ApiKey` у User Secrets та наявність інтернет-з’єднання. |
| Адреса майстер-класу не знаходиться геокодером | Вказати повну адресу у форматі `вулиця, номер будинку, місто`. За відсутності збігів система використовує координати центру Львова за замовчуванням. |

## Використані джерела / література

1. Документація платформи .NET 10. Microsoft Learn. 2026. URL: https://learn.microsoft.com/uk-ua/dotnet/core/whats-new/dotnet-10/overview (дата звернення: 12.11.2026).
2. Документація фреймворку .NET Multi-platform App UI (.NET MAUI). Microsoft Learn. 2026. URL: https://learn.microsoft.com/uk-ua/dotnet/maui/ (дата звернення: 14.11.2026).
3. Розмітка XAML у застосунках .NET MAUI. Microsoft Learn. 2026. URL: https://learn.microsoft.com/uk-ua/shows/dotnet-maui-for-beginners/ (дата звернення: 16.11.2026).
4. Навігація за допомогою .NET MAUI Shell. Microsoft Learn. 2026. URL: https://learn.microsoft.com/uk-ua/dotnet/maui/fundamentals/shell/ (дата звернення: 18.11.2026).
5. Створення веб-API за допомогою ASP.NET Core. Microsoft Learn. 2026. URL: https://learn.microsoft.com/uk-ua/aspnet/core/web-api/ (дата звернення: 20.11.2026).
6. Проміжне програмне забезпечення (Middleware) в ASP.NET Core. Microsoft Learn. 2026. URL: https://learn.microsoft.com/uk-ua/aspnet/core/fundamentals/servers/kestrel/connection-middleware?view=aspnetcore-11.0&viewFallbackFrom=aspnetcore-2.1 (дата звернення: 22.11.2026).
7. Огляд Entity Framework Core та підходу Code First. Microsoft Learn. 2026. URL: https://learn.microsoft.com/uk-ua/ef/core/ (дата звернення: 24.11.2026).
8. Pomelo.EntityFrameworkCore.MySql: провайдер MySQL для Entity Framework Core. GitHub. 2026. URL: https://github.com/PomeloFoundation/Pomelo.EntityFrameworkCore.MySql (дата звернення: 25.11.2026).
9. RFC 7519: JSON Web Token (JWT). Internet Engineering Task Force (IETF). 2015. URL: https://datatracker.ietf.org/doc/html/rfc7519 (дата звернення: 28.11.2026).
10. Безпечне зберігання секретів застосунку під час розробки в ASP.NET Core (Secret Manager). Microsoft Learn. 2026. URL: https://learn.microsoft.com/uk-ua/aspnet/core/security/app-secrets?view=aspnetcore-11.0&tabs=windows%2Cpowershell (дата звернення: 01.12.2026).
11. Gemini API Documentation: Structured Outputs & Text Generation. Google AI for Developers. 2026. URL: https://ai.google.dev/gemini-api/docs (дата звернення: 03.12.2026).
12. Leaflet — an open-source JavaScript library for mobile-friendly interactive maps. Leaflet. 2026. URL: https://leafletjs.com/reference.html (дата звернення: 05.12.2026).
13. Nominatim API Documentation: OpenStreetMap Geocoding Service. OpenStreetMap Foundation. 2026. URL: https://nominatim.org/release-docs/latest/api/Overview/ (дата звернення: 07.12.2026).
14. System.Text.Json: серіалізація та десеріалізація JSON у .NET. Microsoft Learn. 2026. URL: https://learn.microsoft.com/uk-ua/dotnet/standard/serialization/system-text-json/overview (дата звернення: 08.12.2026).
