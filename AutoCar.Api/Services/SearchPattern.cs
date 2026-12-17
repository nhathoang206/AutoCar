namespace AutoCar.Api.Services;

public static class SearchPattern
{
    public static string Contains(string value) => "%" + value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
}
