using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace LibraryOfAlexandria.Models
{
    public class User
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public int? Id { get; set; }
        public List<OwnedGame>? OwnedGames { get; set; }
        public List<Game>? WishListGames { get; set; }
        // store user ids here
        public List<string>? FriendsList { get; set; }
    }
}
