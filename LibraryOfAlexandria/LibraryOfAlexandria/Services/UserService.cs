using MongoDB.Driver;
using LibraryOfAlexandria.Models;
using MongoDB.Bson;

namespace LibraryOfAlexandria.Services
{
    public class UserService
    {
        private readonly IMongoCollection<User> library;

        public UserService(IMongoClient mongoClient, IConfiguration config)
        {
            string databaseName = config["MongoDB:DatabaseName"] ?? "LibraryOfAlexandria";
            var database = mongoClient.GetDatabase(databaseName);
            library = database.GetCollection<User>("Library");
        }

        public async Task<List<User>> GetUsersAsync() =>
            await library.Find(_ => true).ToListAsync();

        public async Task SaveOrUpdateUserAsync(User user)
        {
            var filter = Builders<User>.Filter.Eq(u => u.Id, user.Id);
            // Check if user already exists
            var existingUser = await library.Find(filter).FirstOrDefaultAsync();

            if(existingUser != null)
            {
                user.Id = existingUser.Id;
            }

            await library.ReplaceOneAsync(filter, user, new ReplaceOptions { IsUpsert = true });
        }

        public async Task DeleteUserAsync(User user)
        {
            await library.FindOneAndDeleteAsync(u => u.Id == user.Id);
        }
        
        /// <summary>Finds an account by its database ID, or null if there is none.</summary>
        public async Task<User?> FindByIdAsync(string id) =>
            await library.Find(u => u.Id == id).FirstOrDefaultAsync();

        /// <summary>Finds an account by its linked SteamID64, or null if there is none.</summary>
        public async Task<User?> FindBySteamIdAsync(string steamId) =>
            await library.Find(u => u.SteamId == steamId).FirstOrDefaultAsync();

        // Registration method
        public async Task<bool> RegistrationAsync(User user)
        {
            bool newUserCreated = false;
            var exists = await library.Find(u => u.UserName == user.UserName).FirstOrDefaultAsync();
            if(exists == null)
            {
                user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(user.PasswordHash);
                await library.InsertOneAsync(user);
                newUserCreated = true;
            }
            return newUserCreated;
        }

        // Validation/Login method
        public async Task<User?> ValidationAsync(string userName, string password)
        {
            User user = await library.Find(u => u.UserName == userName).FirstOrDefaultAsync();

            if (user == null || !BCrypt.Net.BCrypt.Verify(password, user.PasswordHash))
            {
                return null;
            }
            else
            {
                return user;
            }
        }
        /// <summary>Case-insensitive username lookup ("test2" finds "Test2"), or null if there is none.</summary>
        public async Task<User?> FindByUserNameAsync(string userName)
        {
            var options = new FindOptions { Collation = new Collation("en", strength: CollationStrength.Secondary) };
            return await library.Find(u => u.UserName == userName, options).FirstOrDefaultAsync();
        }

        /// <summary>Usernames that start with the typed text (case-insensitive), at most 8.</summary>
        public async Task<List<User>> SearchByNameAsync(string prefix)
        {
            var filter = Builders<User>.Filter.Regex(
                u => u.UserName,
                new MongoDB.Bson.BsonRegularExpression("^" + System.Text.RegularExpressions.Regex.Escape(prefix), "i"));
            return await library.Find(filter).Limit(8).ToListAsync();
        }
    }
}
