namespace ExCollab.Core.Models;

public enum ElementRejection
{
    NotAnObject,
    TooLarge,
    InvalidId,
    InvalidVersion,
    InvalidVersionNonce,
    InvalidIsDeleted,
    InvalidFileId,
    ElementLimitReached,
    BoardBytesLimitReached
}
