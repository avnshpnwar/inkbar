namespace ExCollab.Core.Services;

// docs/architecture.md 5.2, Excalidraw's own rule; the conditional upserts in
// the I<Thing>Sql classes apply the same rule in the database
public static class ElementMerge
{
    public static bool Replaces(ElementEntry incoming, ElementEntry? current)
    {
        if (current == null)
            return true;

        if (incoming.Version != current.Version)
            return incoming.Version > current.Version;

        return incoming.VersionNonce < current.VersionNonce;
    }
}
