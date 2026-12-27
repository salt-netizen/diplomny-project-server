# diplomny-project-server

Серверна частина проєкту "клон Booking.com": REST API.

## Технології
- ASP.NET Core Web API (C#)
- Контролери, формат обміну даними: JSON

## Вимоги
- .NET SDK (`dotnet --version` - 10.0.302)
- Visual Studio або VS Code

## Запуск
1. Клонувати репозиторій
2. Скопіювати `appsettings.Example.json` у `appsettings.Development.json` і вписати свої значення (паролі в репозиторій не кладемо)
3. Виконати `dotnet run`
4. Перевірка роботи: https://localhost:5221/api/health

## Структура
- `Controllers` — контролери API
- `Models` — моделі даних
- `DTOs` — моделі запитів і відповідей
- `Services` — бізнес-логіка

## Зв'язок із клієнтом
Цей API використовує клієнтська частина: https://github.com/salt-netizen/diplomny-project-client
CORS дозволений для http://localhost:5173.
Відправлення емейлів з пошти: merydian.tours@gmail.com
Юзернейм: Merydian
Пароль: ehrx mfib jyui nbco

## Команда
- Мамай Надія — backend