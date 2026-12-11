namespace Choco.Application.MediaItems;

public static class MediaStorageKeys
{
    public static string Variant(string storageToken, int width)
    {
        return $"posts/{storageToken}/w{width}.webp";
    }
}
