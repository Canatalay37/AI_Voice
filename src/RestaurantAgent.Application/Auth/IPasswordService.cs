namespace RestaurantAgent.Application.Auth;

/// <summary>One-way password hashing: the original password can never be read back from the hash.</summary>
public interface IPasswordService
{
    string Hash(string password);
    bool Verify(string hash, string password);
}
