using AutoMapper;
using CustomerBot.Chat;

namespace CustomerBot.Chat.Dto;

/// <summary>
/// AutoMapper mappings for chat messages.
/// </summary>
public class ChatMapProfile : Profile
{
    public ChatMapProfile()
    {
        CreateMap<ChatMessage, ChatMessageDto>()
            .ForMember(
                destination => destination.SharedMessageId,
                options => options.MapFrom(source =>
                    source.SharedMessageId.HasValue
                        ? source.SharedMessageId.Value.ToString()
                        : null));
    }
}
