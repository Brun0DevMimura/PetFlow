namespace PetFlow.Blazor.Services
{
    public interface ICid10Service
    {
        Task<List<Cid10Result>> SearchAsync(string query);
    }

    public class Cid10Result
    {
        public string Code { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
    }
}
