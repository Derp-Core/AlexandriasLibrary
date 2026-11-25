using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace LibraryOfAlexandria.Models
{
    public class User
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string? Id { get; set; }
        public string UserName { get; set; }
        public string PasswordHash { get; set; }
        public List<OwnedGame>? OwnedGames { get; set; }
        public List<Game>? WishListGames { get; set; }
        // store user ids here
        public List<string>? FriendsList { get; set; }
    }
}
