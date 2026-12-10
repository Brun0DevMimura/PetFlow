using Google.GenAI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;

namespace PetFlow.Infrastructure.Services.AI
{
    /// <summary>
    /// Fábrica responsável por resolver credenciais e montar a esteira de fallback multi-provider
    /// (Google Gemini + NVIDIA NIM + cascata multimodal de áudio) respeitando SRP.
    /// </summary>
    internal sealed class AiProviderCascadeFactory
    {
        private readonly IConfiguration _configuration;
        private readonly IChatClient? _injectedChatClient;

        public AiProviderCascadeFactory(IConfiguration configuration, IChatClient? injectedChatClient = null)
        {
            _configuration = configuration;
            _injectedChatClient = injectedChatClient;
        }

        public string GetModelName() =>
            _configuration["AiCopilot:ModelName"]
            ?? Environment.GetEnvironmentVariable("AI_COPILOT_MODEL")
            ?? "gemini-3.1-flash-lite";

        public string? GetGeminiApiKey()
        {
            var cfg = _configuration["AiCopilot:ApiKey"];
            if (!string.IsNullOrWhiteSpace(cfg) && !cfg.StartsWith("DEFINIDO_VIA_ENV_VAR"))
                return cfg;

            return Environment.GetEnvironmentVariable("AI_COPILOT_API_KEY")
                ?? Environment.GetEnvironmentVariable("GOOGLE_GENAI_API_KEY")
                ?? Environment.GetEnvironmentVariable("GEMINI_API_KEY");
        }

        public string? GetNvidiaApiKey()
        {
            var cfg = _configuration["AiCopilot:NvidiaApiKey"];
            if (!string.IsNullOrWhiteSpace(cfg) && !cfg.StartsWith("DEFINIDO_VIA_ENV_VAR"))
                return cfg;

            return Environment.GetEnvironmentVariable("AI_COPILOT_NVIDIA_API_KEY")
                ?? Environment.GetEnvironmentVariable("NVIDIA_API_KEY");
        }

        public string GetNvidiaEndpoint() =>
            _configuration["AiCopilot:NvidiaEndpoint"] ?? "https://integrate.api.nvidia.com/v1";

        public List<(string Provider, string Model, Func<bool, IChatClient?> ClientFactory)> BuildTextCascade()
        {
            if (_injectedChatClient != null)
            {
                return new List<(string Provider, string Model, Func<bool, IChatClient?> ClientFactory)>
                {
                    ("InjectedClient", "mock", withFunc => withFunc
                        ? new ChatClientBuilder(_injectedChatClient).UseFunctionInvocation().Build()
                        : _injectedChatClient)
                };
            }

            var list = new List<(string Provider, string Model, Func<bool, IChatClient?> ClientFactory)>();

            var geminiKey = GetGeminiApiKey();
            if (!string.IsNullOrWhiteSpace(geminiKey))
            {
                var geminiModel = GetModelName();
                list.Add(("Google Gemini", geminiModel, withFunc =>
                {
                    var raw = new Client(apiKey: geminiKey).AsIChatClient(geminiModel);
                    return withFunc ? new ChatClientBuilder(raw).UseFunctionInvocation().Build() : raw;
                }));
            }

            var nvidiaKey = GetNvidiaApiKey();
            if (!string.IsNullOrWhiteSpace(nvidiaKey))
            {
                var endpoint = new Uri(GetNvidiaEndpoint());
                var openAiClient = new OpenAI.OpenAIClient(
                    new System.ClientModel.ApiKeyCredential(nvidiaKey),
                    new OpenAI.OpenAIClientOptions
                    {
                        Endpoint = endpoint,
                        NetworkTimeout = TimeSpan.FromSeconds(20)
                    });

                string[] nvidiaModels =
                {
                    "minimaxai/minimax-m3.1-flash",
                    "z-ai/glm-5.3-flash",
                    "mistralai/mistral-large-4-1t-a52b",
                    "nvidia/nemotron-3.5-lightning-30b-a3b"
                };

                foreach (var model in nvidiaModels)
                {
                    var m = model;
                    list.Add(($"NVIDIA ({m})", m, withFunc =>
                    {
                        var raw = openAiClient.GetChatClient(m).AsIChatClient();
                        return withFunc ? new ChatClientBuilder(raw).UseFunctionInvocation().Build() : raw;
                    }));
                }
            }

            return list;
        }

        public List<(string Model, IChatClient Client)> BuildAudioMultimodalCascade()
        {
            var audioClients = new List<(string Model, IChatClient Client)>();
            if (_injectedChatClient != null)
            {
                audioClients.Add(("mock", _injectedChatClient));
                return audioClients;
            }

            var geminiKey = GetGeminiApiKey();
            if (string.IsNullOrWhiteSpace(geminiKey))
                return audioClients;

            var audioModels = new[]
            {
                GetModelName(),
                "gemini-3.5-flash-lite",
                "gemini-3.5-flash",
                "gemini-3.8-flash"
            }.Distinct(StringComparer.OrdinalIgnoreCase);

            foreach (var model in audioModels)
                audioClients.Add((model, new Client(apiKey: geminiKey).AsIChatClient(model)));

            return audioClients;
        }

        public IChatClient? CreatePrimaryClient(bool withFunctionInvocation)
        {
            var cascade = BuildTextCascade();
            return cascade.Count > 0 ? cascade[0].ClientFactory(withFunctionInvocation) : null;
        }
    }
}
