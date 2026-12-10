namespace PetFlow.Blazor.Services
{
    public interface INavigationService
    {
        event Action? OnNavigate;
        void NotifyNavigation();
    }

    public class NavigationService : INavigationService
    {
        public event Action? OnNavigate;

        public void NotifyNavigation()
        {
            OnNavigate?.Invoke();
        }
    }
}
