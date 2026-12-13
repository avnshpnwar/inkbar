namespace InkYard.Core.Models;

public sealed record ElementRejected(ElementRejection Reason);

public readonly union ElementReadResult(ElementEntry, ElementRejected);
