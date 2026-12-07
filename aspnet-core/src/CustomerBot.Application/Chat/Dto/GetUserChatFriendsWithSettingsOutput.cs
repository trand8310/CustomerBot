using System;
using System.Collections.Generic;
using Castle.Components.DictionaryAdapter;
using CustomerBot.Friendships.Dto;

namespace CustomerBot.Chat.Dto;

public class GetUserChatFriendsWithSettingsOutput
{
    public DateTime ServerTime { get; set; }

    public string CurrentUserProfilePictureContent { get; set; }

    public List<FriendDto> Friends { get; set; }

    public GetUserChatFriendsWithSettingsOutput()
    {
        Friends = new EditableList<FriendDto>();
    }
}

