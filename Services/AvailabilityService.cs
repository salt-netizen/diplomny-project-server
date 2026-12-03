
using DiplomnyProject.Server.Data;

namespace DiplomnyProject.Server.Services;

public class AvailabilityService
{
    private readonly AppDbContext _db;

    public AvailabilityService(AppDbContext db)
    {
        _db = db;
    }
}
