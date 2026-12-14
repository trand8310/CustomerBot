using System.ComponentModel.DataAnnotations;

namespace CustomerBot.Sessions.Dto;

public class ChangeGravatarPreferenceInput
{
    [Required]
    public bool? UseGravatar { get; set; }
}
