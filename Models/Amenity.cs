namespace DiplomnyProject.Server.Models;

public class Amenity
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Icon { get; set; }
    public List<Property> Properties { get; set; } = new();
}
