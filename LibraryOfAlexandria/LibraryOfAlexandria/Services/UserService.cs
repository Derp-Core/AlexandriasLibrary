using MongoDB.Driver;
using LibraryOfAlexandria.Models;

namespace LibraryOfAlexandria.Services
{
    public class UserService
    {
        private readonly IMongoCollection<User> library;

        public UserService(IMongoClient mongoClient, IConfiguration config)
        {
            string databaseName = config["MongoDb:ConnectionString"] ?? "LibraryOfAlexandria";
            var database = mongoClient.GetDatabase(databaseName);
            library = database.GetCollection<User>("Library");
        }

        public async Task<List<User>> GetUsersAsync() =>
            await library.Find(_ => true).ToListAsync();

        public async Task SaveOrUpdateUserAsync(User user)
        {
            var filter = Builders<User>.Filter.Eq(u => u.Id, user.Id);
            // Check if user already exists
            var existingUser = library.Find(filter).FirstOrDefaultAsync();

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
    }
}
