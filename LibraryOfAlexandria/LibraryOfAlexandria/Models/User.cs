using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using System.ComponentModel.DataAnnotations;

namespace LibraryOfAlexandria.Models
{
    public class User
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string? Id { get; set; }
        [Required]
        public string SteamId { get; set; }
        [Required]
        public string UserName { get; set; }
        [Required]
        public string PasswordHash { get; set; }
        public List<OwnedGame>? OwnedGames { get; set; }
        public List<Game>? WishListGames { get; set; }
        // store user ids here
        public List<string>? FriendsList { get; set; }
    }
}
