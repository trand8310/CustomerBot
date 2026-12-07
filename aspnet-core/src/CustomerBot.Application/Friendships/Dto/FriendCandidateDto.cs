using System;

namespace CustomerBot.Friendships.Dto;

public class FriendCandidateDto
{
    public long UserId { get; set; }
    public int? TenantId { get; set; }
    public string UserName { get; set; }
    public string DisplayName { get; set; }
    public string TenantName { get; set; }
    public Guid? ProfilePictureId { get; set; }
    public string ProfilePictureContent { get; set; }
    public bool IsOnline { get; set; }
}
