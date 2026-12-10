namespace PetFlow.Blazor.Services
{
    public enum Severity
    {
        Normal,
        Info,
        Success,
        Warning,
        Error
    }

    public class ToastOptions
    {
        public string Message { get; set; } = "";
        public Severity Severity { get; set; } = Severity.Normal;
        public string? ActionText { get; set; }
        public Func<Task>? OnAction { get; set; }
        public int DurationMs { get; set; } = 5000;
    }

    public interface ISnackbar
    {
        void Add(string message, Severity severity = Severity.Normal);
        void Add(string message, Severity severity, string actionText, Func<Task> onAction, int durationMs = 6000);
        void Add(ToastOptions options);
    }

    public class SnackbarService : ISnackbar
    {
        public event Action<ToastOptions>? OnShow;

        public void Add(string message, Severity severity = Severity.Normal)
        {
            Add(new ToastOptions
            {
                Message = message,
                Severity = severity,
                DurationMs = 5000
            });
        }

        public void Add(string message, Severity severity, string actionText, Func<Task> onAction, int durationMs = 6000)
        {
            Add(new ToastOptions
            {
                Message = message,
                Severity = severity,
                ActionText = actionText,
                OnAction = onAction,
                DurationMs = durationMs
            });
        }

        public void Add(ToastOptions options)
        {
            OnShow?.Invoke(options);
        }
    }
}
