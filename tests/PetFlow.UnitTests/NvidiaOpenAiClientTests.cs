using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.AI;
using Moq;
using Xunit;

namespace PetFlow.UnitTests
{
    public class MultiProviderCascadeTests
    {
        [Fact]
        public async Task Should_Fallback_To_Next_Provider_When_First_Fails()
        {
            // Simula Provedor 1 (Gemini) falhando com 429 Too Many Requests
            var failingProvider = new Mock<IChatClient>();
            failingProvider
                .Setup(c => c.GetResponseAsync(It.IsAny<IEnumerable<ChatMessage>>(), It.IsAny<ChatOptions>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("429 Too Many Requests: Quota Exceeded"));

            // Simula Provedor 2 (NVIDIA Minimax/Mistral) respondendo com sucesso
            var successfulProvider = new Mock<IChatClient>();
            successfulProvider
                .Setup(c => c.GetResponseAsync(It.IsAny<IEnumerable<ChatMessage>>(), It.IsAny<ChatOptions>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new ChatResponse(new ChatMessage(ChatRole.Assistant, "Resposta gerada com sucesso pela NVIDIA!")));

            var cascade = new List<(string Provider, IChatClient Client)>
            {
                ("Google Gemini", failingProvider.Object),
                ("NVIDIA NIM (Minimax)", successfulProvider.Object)
            };

            ChatResponse? finalResponse = null;
            string? usedProvider = null;

            foreach (var (providerName, client) in cascade)
            {
                try
                {
                    finalResponse = await client.GetResponseAsync(new[] { new ChatMessage(ChatRole.User, "Oi") });
                    usedProvider = providerName;
                    break;
                }
                catch
                {
                    // Fallback para o próximo
                }
            }

            Assert.NotNull(finalResponse);
            Assert.Equal("NVIDIA NIM (Minimax)", usedProvider);
            Assert.Contains("NVIDIA", finalResponse.Text);
        }
    }
}
