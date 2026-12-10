namespace PetFlow.Domain.Enums
{
    public enum PetSpecies
    {
        Dog = 1,
        Cat = 2,
        Other = 3
    }

    public enum PetSize
    {
        P = 1,
        M = 2,
        G = 3,
        GG = 4
    }

    public enum PetCoatType
    {
        Short = 1,
        Long = 2,
        Double = 3,
        Curly = 4
    }

    public enum PetAppointmentStatus
    {
        Scheduled = 1,      // Agendado
        CheckedIn = 2,      // Check-in
        Bathing = 3,        // No Banho
        DryingGrooming = 4, // Secagem / Tosa
        Ready = 5,          // Pronto para retirada
        Delivered = 6,      // Entregue
        Cancelled = 7,      // Cancelado
        NoShow = 8          // Faltou
    }

    public enum PetPlanStatus
    {
        Active = 1,
        Expired = 2,
        Cancelled = 3,
        Exhausted = 4
    }
}

