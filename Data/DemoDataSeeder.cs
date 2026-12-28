using DiplomnyProject.Server.Models;

using Microsoft.EntityFrameworkCore;

namespace DiplomnyProject.Server.Data;

public static class DemoDataSeeder
{
    private sealed record CitySeed(string Name, string ImageUrl);
    private sealed record AmenitySeed(string Name, string Icon);
    private sealed record DaySeed(string Title, string Description);
    private sealed record RouteSeed(string Name, double Latitude, double Longitude);

    private sealed record TourSeed(
        string Name,
        TourType Type,
        string CityName,
        int DurationDays,
        decimal Price,
        string Description,
        string Included,
        string NotIncluded,
        string TravelConditions,
        string CancellationPolicy,
        string MainPhoto,
        int TotalSeats,
        DateOnly FirstDeparture,
        DateOnly SecondDeparture,
        DaySeed[] Days,
        RouteSeed[] Route);

    public static async Task SeedAsync(
        AppDbContext db,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(db);

        var ukraine = await db.Countries
            .FirstOrDefaultAsync(x => x.Code == "UA", cancellationToken);

        if (ukraine is null)
        {
            throw new InvalidOperationException(
                "Країну UA не знайдено. Спочатку виконайте CountrySeeder.");
        }

        await SeedCitiesAsync(db, ukraine.Id, cancellationToken);
        await SeedAmenitiesAsync(db, cancellationToken);

        await db.SaveChangesAsync(cancellationToken);

        await SeedToursAsync(db, cancellationToken);

        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task SeedCitiesAsync(
        AppDbContext db,
        int countryId,
        CancellationToken cancellationToken)
    {
        CitySeed[] cities =
        [
        new("Київ", "https://commons.wikimedia.org/wiki/Special:FilePath/Kyiv-Saint_Sophia_Cathedral-east_view.jpg?width=1200"),
        new("Львів", "https://commons.wikimedia.org/wiki/Special:FilePath/2017-05-25_Market_Square,_Lviv_10.jpg?width=1200"),
        new("Одеса", "https://commons.wikimedia.org/wiki/Special:FilePath/Odesa_Potiomkin_stairway_DSC_3393_51-101-1026.JPG?width=1200"),
        new("Чернівці", "https://commons.wikimedia.org/wiki/Special:FilePath/Chernivtsi_University_%283%29.jpg?width=1200"),
        new("Дніпро", "https://commons.wikimedia.org/wiki/Special:FilePath/%D0%9C%D0%BE%D0%BD%D0%B0%D1%81%D1%82%D0%B8%D1%80%D1%81%D1%8C%D0%BA%D1%96%D0%B9_%D0%BE%D1%81%D1%82%D1%80%D1%96%D0%B2_%D1%82%D0%B0_%D0%BC%D0%BE%D1%81%D1%82%D0%B8.jpg?width=1200"),
        new("Поляниця", "https://commons.wikimedia.org/wiki/Special:FilePath/Ski_Resort_Bukovel,_Polyanytsya,_Ivano-Frankivs%27ka_oblast,_Ukraine_-_panoramio.jpg?width=1200")
        ];

        var existingNames = await db.Cities
            .Where(x => x.CountryId == countryId)
            .Select(x => x.Name)
            .ToListAsync(cancellationToken);

        var existing = existingNames.ToHashSet(
            StringComparer.OrdinalIgnoreCase);

        foreach (var city in cities)
        {
            if (!existing.Add(city.Name))
                continue;

            db.Cities.Add(new City
            {
                Name = city.Name,
                CountryId = countryId,
                ImageUrl = city.ImageUrl
            });
        }
    }

    private static async Task SeedAmenitiesAsync(
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        AmenitySeed[] amenities =
        [
            new("Wi-Fi", "wifi"),
            new("Басейн", "pool"),
            new("Паркінг", "parking"),
            new("Кондиціонер", "air-conditioner"),
            new("Сніданок", "breakfast"),
            new("Пральна машина", "washing-machine"),
            new("Домашні тварини дозволені", "pets"),
            new("Спа та оздоровлення", "spa")
        ];

        var existingNames = await db.Amenities
            .Select(x => x.Name)
            .ToListAsync(cancellationToken);

        var existing = existingNames.ToHashSet(
            StringComparer.OrdinalIgnoreCase);

        foreach (var amenity in amenities)
        {
            if (!existing.Add(amenity.Name))
                continue;

            db.Amenities.Add(new Amenity
            {
                Name = amenity.Name,
                Icon = amenity.Icon
            });
        }
    }

    private static async Task SeedToursAsync(
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var manager = await db.Users
            .Where(x => !x.IsDeleted && !x.IsBlocked)
            .Where(x =>
                x.Role == UserRole.TouristCompanyManager ||
                x.Role == UserRole.Admin)
            .OrderBy(x =>
                x.Role == UserRole.TouristCompanyManager ? 0 : 1)
            .FirstOrDefaultAsync(cancellationToken);

        if (manager is null)
        {
            return;
        }

        var cityIds = await db.Cities
            .Where(x => x.Country.Code == "UA")
            .ToDictionaryAsync(
                x => x.Name,
                x => x.Id,
                StringComparer.OrdinalIgnoreCase,
                cancellationToken);

        TourSeed[] tours =
        [
            new(
                "Вікенд у Львові: історія та смак міста",
                TourType.Excursion,
                "Львів",
                3,
                4200m,
                "Насичена подорож до міста кави, старовинної архітектури та затишних вуличок.",
                "Проживання 2 ночі, супровід гіда, оглядова екскурсія.",
                "Залізничні квитки, особисті витрати та додаткове харчування.",
                "Збір групи у Львові. Рекомендуємо зручне взуття.",
                "Повернення коштів відповідно до умов скасування бронювання.",
                "https://encrypted-tbn0.gstatic.com/images?q=tbn:ANd9GcQy6aeDIIG1XDWlOzaylCpNaOkBT-Gx7IUDAka09I1vQA&s=10",
                18,
                new DateOnly(2027, 2, 12),
                new DateOnly(2027, 3, 12),
                [
                    new("Знайомство зі Львовом", "Прогулянка площею Ринок та історичним центром."),
                    new("Архітектура та культура", "Відвідування архітектурних пам'яток."),
                    new("Ранкова кава", "Ранкова прогулянка та завершення туру.")
                ],
                [
                    new("Площа Ринок", 49.8419, 24.0315),
                    new("Львівська опера", 49.8442, 24.0266),
                    new("Високий замок", 49.8489, 24.0395)
                ]),

            new(
                "Карпатський відпочинок у Буковелі",
                TourType.Mountain,
                "Поляниця",
                3,
                6900m,
                "Гірське повітря, мальовничі краєвиди та активний відпочинок у Карпатах.",
                "Проживання 2 ночі, супровід координатора.",
                "Прокат спорядження, підйомники та додаткові розваги.",
                "Для гірських прогулянок потрібне відповідне взуття.",
                "Умови скасування визначаються правилами бронювання.",
                "https://encrypted-tbn0.gstatic.com/images?q=tbn:ANd9GcQz6pVLM7RcKuSbwKpWLTu_dB7Sb7BhR1n5R0LLwZtdFw&s=10",
                16,
                new DateOnly(2027, 1, 22),
                new DateOnly(2027, 2, 19),
                [
                    new("Прибуття в Карпати", "Заселення та оглядова прогулянка."),
                    new("Гірські панорами", "Прогулянка до мальовничих оглядових локацій."),
                    new("Відпочинок та повернення", "Ранок у горах та виїзд додому.")
                ],
                [
                    new("Буковель", 48.3575, 24.4120),
                    new("Оглядова локація Карпат", 48.3500, 24.4300)
                ]),

            new(
                "Одеса: море, архітектура та гастрономія",
                TourType.Beach,
                "Одеса",
                3,
                5100m,
                "Знайомство з Одесою: морські краєвиди, архітектура та прогулянки центром.",
                "Проживання 2 ночі, оглядова екскурсія.",
                "Проїзд до Одеси, харчування та особисті витрати.",
                "Програма може змінюватися залежно від безпекової ситуації.",
                "Повернення коштів за правилами бронювання.",
                "https://encrypted-tbn0.gstatic.com/images?q=tbn:ANd9GcSARxTIOtER4Yd8uF4utAEtLlWocgS42ZLtLzY7-pE5aw&s=10",
                20,
                new DateOnly(2027, 5, 14),
                new DateOnly(2027, 6, 11),
                [
                    new("Історичний центр", "Прогулянка центральними вулицями."),
                    new("Морські краєвиди", "Відвідування приморських локацій."),
                    new("Гастрономічна Одеса", "Знайомство з локальною кухнею.")
                ],
                [
                    new("Потьомкінські сходи", 46.4891, 30.7417),
                    new("Оперний театр", 46.4850, 30.7417),
                    new("Приморський бульвар", 46.4880, 30.7410)
                ]),

            new(
                "Київ за два дні: головні пам'ятки столиці",
                TourType.Excursion,
                "Київ",
                2,
                2800m,
                "Екскурсійна подорож столицею з відвідуванням історичних районів.",
                "Оглядова екскурсія та супровід гіда.",
                "Проживання, проїзд, харчування та додаткові квитки.",
                "Місце збору повідомляється учасникам перед початком туру.",
                "Скасування відповідно до правил сервісу.",
                "https://encrypted-tbn0.gstatic.com/images?q=tbn:ANd9GcQVyy0fimVr288UNEECSwJTEFFjUZUyV6nrs5YueSygLA&s=10",
                20,
                new DateOnly(2027, 1, 16),
                new DateOnly(2027, 2, 13),
                [
                    new("Старий Київ", "Знайомство з історичним центром."),
                    new("Київ сучасний", "Оглядові локації та завершення подорожі.")
                ],
                [
                    new("Софійська площа", 50.4529, 30.5143),
                    new("Андріївський узвіз", 50.4590, 30.5238),
                    new("Поштова площа", 50.4598, 30.5238)
                ])
        ];

        foreach (var seed in tours)
        {
            if (!cityIds.TryGetValue(seed.CityName, out var cityId))
                continue;

            var exists = await db.Tours.AnyAsync(
                x => x.Name == seed.Name && x.CityId == cityId,
                cancellationToken);

            if (exists)
                continue;

            var tour = new Tour
            {
                ManagerId = manager.Id,
                Name = seed.Name,
                Type = seed.Type,
                CityId = cityId,
                DurationDays = seed.DurationDays,
                PricePerPerson = seed.Price,
                Description = seed.Description,
                Included = seed.Included,
                NotIncluded = seed.NotIncluded,
                TravelConditions = seed.TravelConditions,
                CancellationPolicy = seed.CancellationPolicy,
                Status = ModerationStatus.Published,
                Rating = 0,
                ReviewsCount = 0,
                CreatedAt = DateTime.UtcNow,

                Dates =
                [
                    new TourDate
                    {
                        DepartureDate = seed.FirstDeparture,
                        TotalSeats = seed.TotalSeats,
                        AvailableSeats = seed.TotalSeats
                    },
                    new TourDate
                    {
                        DepartureDate = seed.SecondDeparture,
                        TotalSeats = seed.TotalSeats,
                        AvailableSeats = seed.TotalSeats
                    }
                ],

                Days = seed.Days.Select((day, index) => new TourDay
                {
                    DayNumber = index + 1,
                    Title = day.Title,
                    Description = day.Description
                }).ToList(),

                RoutePoints = seed.Route.Select((point, index) =>
                    new TourRoutePoint
                    {
                        SortOrder = index + 1,
                        Name = point.Name,
                        Latitude = point.Latitude,
                        Longitude = point.Longitude
                    }).ToList(),

                Photos =
                [
                    new Photo
                    {
                        Url = seed.MainPhoto,
                        IsMain = true,
                        SortOrder = 1
                    }
                ]
            };

            db.Tours.Add(tour);
        }
    }
}