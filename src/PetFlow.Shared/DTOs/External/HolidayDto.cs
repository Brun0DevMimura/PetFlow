namespace PetFlow.Shared.DTOs.External
{
    public class HolidayDto
    {
        public string Date { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;

        public DateTime ParsedDate => DateTime.Parse(Date);
    }
}
