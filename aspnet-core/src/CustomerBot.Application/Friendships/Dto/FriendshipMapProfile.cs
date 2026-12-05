using AutoMapper;
using CustomerBot.Friendships;
using CustomerBot.Friendships.Cache;

namespace CustomerBot.Friendships.Dto;

/// <summary>
/// AutoMapper mappings for chat friendships.
/// </summary>
public class FriendshipMapProfile : Profile
{
    public FriendshipMapProfile()
    {


        CreateMap<Friendship, FriendDto>();
        CreateMap<FriendCacheItem, FriendDto>();
    }
}
