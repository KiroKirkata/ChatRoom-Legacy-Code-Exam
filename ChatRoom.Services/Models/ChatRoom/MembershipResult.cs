namespace ChatRoom.Services.Models.ChatRoom
{
    /// <summary>
    /// Outcome of a membership change requested by a room owner.
    /// Only <see cref="Success"/> means the membership data was changed.
    /// </summary>
    public enum MembershipResult
    {
        Success,
        RoomNotFound,
        UserNotFound,
        NotOwner,
        AlreadyMember,
        NotMember,
        CannotRemoveOwner,
    }
}
