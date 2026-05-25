namespace UrlShortener.Application.Interfaces;

public interface IBase62Encoder
{
    string Encode(long id);
    long Decode(string code);
}
