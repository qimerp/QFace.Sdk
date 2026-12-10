namespace QFace.Sdk.MongoDb.MultiTenant.Repositories;

    public interface IUserRepository : IMongoRepository<User>
    {
        Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default);
        
        Task<User?> GetByUsernameAsync(string username, CancellationToken cancellationToken = default);
        
        Task<bool> EmailExistsAsync(string email, string? excludeUserId = null, CancellationToken cancellationToken = default);
        
        Task<bool> UsernameExistsAsync(string username, string? excludeUserId = null, CancellationToken cancellationToken = default);
        
        Task<bool> UpdatePasswordAsync(string userId, string passwordHash, string passwordSalt, CancellationToken cancellationToken = default);
    }
    
    
    public class UserRepository : MongoRepository<User>, IUserRepository
    {
        public UserRepository(
            IMongoDatabase database,
            string collectionName,
            ILogger<UserRepository> logger)
            : base(database, collectionName, logger)
        {
        }
        
        public async Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrEmpty(email))
                return null;
                
            return await FindOneAsync(u => u.Email == email.ToLowerInvariant(), cancellationToken: cancellationToken);
        }
        
        public async Task<User?> GetByUsernameAsync(string username, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrEmpty(username))
                return null;
                
            return await FindOneAsync(u => u.Username == username.ToLowerInvariant(), cancellationToken: cancellationToken);
        }
        
        public async Task<bool> EmailExistsAsync(string email, string? excludeUserId = null, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrEmpty(email))
                return false;
                
            var normalizedEmail = email.ToLowerInvariant();
            
            Expression<Func<User, bool>> filter;
            if (string.IsNullOrEmpty(excludeUserId))
            {
                filter = u => u.Email == normalizedEmail;
            }
            else
            {
                filter = u => u.Email == normalizedEmail && u.Id != excludeUserId;
            }
            
            var count = await CountAsync(filter, cancellationToken: cancellationToken);
            return count > 0;
        }
        
        public async Task<bool> UsernameExistsAsync(string username, string? excludeUserId = null, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrEmpty(username))
                return false;
                
            var normalizedUsername = username.ToLowerInvariant();
            
            Expression<Func<User, bool>> filter;
            if (string.IsNullOrEmpty(excludeUserId))
            {
                filter = u => u.Username == normalizedUsername;
            }
            else
            {
                filter = u => u.Username == normalizedUsername && u.Id != excludeUserId;
            }
            
            var count = await CountAsync(filter, cancellationToken: cancellationToken);
            return count > 0;
        }
        
        public async Task<bool> UpdatePasswordAsync(string userId, string passwordHash, string passwordSalt, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrEmpty(userId))
                return false;
                
            var filter = Builders<User>.Filter.Eq(u => u.Id, userId);
            var update = Builders<User>.Update
                .Set(u => u.PasswordHash, passwordHash)
                .Set(u => u.PasswordSalt, passwordSalt)
                .Set(u => u.LastPasswordChangeDate, DateTime.UtcNow)
                .Set(u => u.LastModifiedDate, DateTime.UtcNow);
                
            var result = await _collection.UpdateOneAsync(filter, update, cancellationToken: cancellationToken);
            return result.ModifiedCount > 0;
        }
        
        public override async Task CreateIndexesAsync(CancellationToken cancellationToken = default)
        {
            await base.CreateIndexesAsync(cancellationToken);
            
            var emailIndexModel = new CreateIndexModel<User>(
                Builders<User>.IndexKeys.Ascending(u => u.Email),
                new CreateIndexOptions { Unique = true, Background = true, Name = "email_unique_idx" }
            );
            
            await _collection.Indexes.CreateOneAsync(emailIndexModel, cancellationToken: cancellationToken);
            
            var usernameIndexModel = new CreateIndexModel<User>(
                Builders<User>.IndexKeys.Ascending(u => u.Username),
                new CreateIndexOptions { Unique = true, Background = true, Name = "username_unique_idx" }
            );
            
            await _collection.Indexes.CreateOneAsync(usernameIndexModel, cancellationToken: cancellationToken);
        }
    }
    
    
    public interface IRefreshTokenRepository : IMongoRepository<RefreshToken>
    {
        Task<RefreshToken?> GetByTokenAsync(string token, CancellationToken cancellationToken = default);
        
        Task<IEnumerable<RefreshToken>> GetActiveTokensForUserAsync(
            string userId, 
            string? tenantId = null, 
            CancellationToken cancellationToken = default);
            
        Task<bool> RevokeTokenAsync(
            string token, 
            string reason, 
            string? replacedByToken = null, 
            CancellationToken cancellationToken = default);
            
        Task<int> RevokeAllUserTokensAsync(
            string userId, 
            string reason, 
            string? tenantId = null, 
            CancellationToken cancellationToken = default);
            
        Task<int> PurgeExpiredTokensAsync(CancellationToken cancellationToken = default);
    }
    
    public class RefreshTokenRepository : MongoRepository<RefreshToken>, IRefreshTokenRepository
    {
        public RefreshTokenRepository(
            IMongoDatabase database,
            string collectionName,
            ILogger<RefreshTokenRepository> logger)
            : base(database, collectionName, logger)
        {
        }
        
        public async Task<RefreshToken?> GetByTokenAsync(string token, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrEmpty(token))
                return null;
                
            return await FindOneAsync(t => t.Token == token, cancellationToken: cancellationToken);
        }
        
        public async Task<IEnumerable<RefreshToken>> GetActiveTokensForUserAsync(
            string userId, 
            string? tenantId = null, 
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrEmpty(userId))
                return Enumerable.Empty<RefreshToken>();
                
            Expression<Func<RefreshToken, bool>> filter;
            
            if (string.IsNullOrEmpty(tenantId))
            {
                filter = t => t.UserId == userId && !t.IsRevoked && t.ExpiresAt > DateTime.UtcNow;
            }
            else
            {
                filter = t => t.UserId == userId && t.TenantId == tenantId && !t.IsRevoked && t.ExpiresAt > DateTime.UtcNow;
            }
            
            return await FindAsync(filter, cancellationToken: cancellationToken);
        }
        
        public async Task<bool> RevokeTokenAsync(
            string token, 
            string reason, 
            string? replacedByToken = null, 
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrEmpty(token))
                return false;
                
            var filter = Builders<RefreshToken>.Filter.Eq(t => t.Token, token);
            var update = Builders<RefreshToken>.Update
                .Set(t => t.IsRevoked, true)
                .Set(t => t.RevokedAt, DateTime.UtcNow)
                .Set(t => t.RevocationReason, reason)
                .Set(t => t.LastModifiedDate, DateTime.UtcNow);
                
            if (!string.IsNullOrEmpty(replacedByToken))
            {
                update = update.Set(t => t.ReplacedByToken, replacedByToken);
            }
            
            var result = await _collection.UpdateOneAsync(filter, update, cancellationToken: cancellationToken);
            return result.ModifiedCount > 0;
        }
        
        public async Task<int> RevokeAllUserTokensAsync(
            string userId, 
            string reason, 
            string? tenantId = null, 
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrEmpty(userId))
                return 0;
                
            var now = DateTime.UtcNow;
            
            FilterDefinition<RefreshToken> filter;
            if (string.IsNullOrEmpty(tenantId))
            {
                filter = Builders<RefreshToken>.Filter.And(
                    Builders<RefreshToken>.Filter.Eq(t => t.UserId, userId),
                    Builders<RefreshToken>.Filter.Eq(t => t.IsRevoked, false),
                    Builders<RefreshToken>.Filter.Gt(t => t.ExpiresAt, now)
                );
            }
            else
            {
                filter = Builders<RefreshToken>.Filter.And(
                    Builders<RefreshToken>.Filter.Eq(t => t.UserId, userId),
                    Builders<RefreshToken>.Filter.Eq(t => t.TenantId, tenantId),
                    Builders<RefreshToken>.Filter.Eq(t => t.IsRevoked, false),
                    Builders<RefreshToken>.Filter.Gt(t => t.ExpiresAt, now)
                );
            }
            
            var update = Builders<RefreshToken>.Update
                .Set(t => t.IsRevoked, true)
                .Set(t => t.RevokedAt, now)
                .Set(t => t.RevocationReason, reason)
                .Set(t => t.LastModifiedDate, now);
                
            var result = await _collection.UpdateManyAsync(filter, update, cancellationToken: cancellationToken);
            return (int)result.ModifiedCount;
        }
        
        public async Task<int> PurgeExpiredTokensAsync(CancellationToken cancellationToken = default)
        {
            var cutoff = DateTime.UtcNow.AddDays(-30);
            
            var filter = Builders<RefreshToken>.Filter.Lt(t => t.ExpiresAt, cutoff);
            var result = await _collection.DeleteManyAsync(filter, cancellationToken);
            
            return (int)result.DeletedCount;
        }
        
        public override async Task CreateIndexesAsync(CancellationToken cancellationToken = default)
        {
            await base.CreateIndexesAsync(cancellationToken);
            
            var tokenIndexModel = new CreateIndexModel<RefreshToken>(
                Builders<RefreshToken>.IndexKeys.Ascending(t => t.Token),
                new CreateIndexOptions { Unique = true, Background = true, Name = "token_unique_idx" }
            );
            
            await _collection.Indexes.CreateOneAsync(tokenIndexModel, cancellationToken: cancellationToken);
            
            var userIdIndexModel = new CreateIndexModel<RefreshToken>(
                Builders<RefreshToken>.IndexKeys.Ascending(t => t.UserId),
                new CreateIndexOptions { Background = true, Name = "user_id_idx" }
            );
            
            await _collection.Indexes.CreateOneAsync(userIdIndexModel, cancellationToken: cancellationToken);
            
            var userTenantIndexModel = new CreateIndexModel<RefreshToken>(
                Builders<RefreshToken>.IndexKeys
                    .Ascending(t => t.UserId)
                    .Ascending(t => t.TenantId),
                new CreateIndexOptions { Background = true, Name = "user_tenant_idx" }
            );
            
            await _collection.Indexes.CreateOneAsync(userTenantIndexModel, cancellationToken: cancellationToken);
            
            var expiryIndexModel = new CreateIndexModel<RefreshToken>(
                Builders<RefreshToken>.IndexKeys.Ascending(t => t.ExpiresAt),
                new CreateIndexOptions { Background = true, Name = "expiry_idx" }
            );
            
            await _collection.Indexes.CreateOneAsync(expiryIndexModel, cancellationToken: cancellationToken);
        }
    }