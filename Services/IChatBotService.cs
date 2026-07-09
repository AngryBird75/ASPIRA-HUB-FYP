using AspiraHub.Models;

namespace AspiraHub.Services
{
    public interface IChatBotService
    {
        Task<List<ChatMessage>> GetHistoryAsync(int userId);
        Task<ChatMessage> SendMessageAsync(int userId, string role, string userMessage);
    }
}
