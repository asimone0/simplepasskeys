# Simple Passkeys Demo

A minimal ASP.NET Core Web API demonstration of passkey (WebAuthn) authentication using Entity Framework Core and SQLite.

## ⚠️ Important Note

This is a **simplified demonstration** for educational purposes. In a production environment, you should use a proper FIDO2/WebAuthn library like [Fido2](https://github.com/passwordless-lib/fido2-net-lib) for complete security validation.

## Architecture

This API uses a **stateless design** suitable for production REST APIs:
- **IMemoryCache** stores temporary challenge data instead of sessions
- **Challenge IDs** are used to correlate begin/complete flows
- **No session state** - each request is independent
- **Base64URL encoding** for WebAuthn compatibility

## Features

- ✅ User registration with passkeys
- ✅ Username-based authentication
- ✅ Usernameless authentication (resident keys)
- ✅ SQLite database with Entity Framework Core
- ✅ Swagger API documentation
- ✅ Interactive HTML test page

## Getting Started

### Prerequisites

- .NET 9.0 SDK
- A modern browser that supports WebAuthn (Chrome, Firefox, Safari, Edge)

### Running the Application

1. **Clone or download** this project
2. **Navigate** to the project directory
3. **Run** the application:
   ```bash
   dotnet run
   ```
4. **Open** your browser and navigate to `http://localhost:5000`

### API Endpoints

The API provides the following endpoints:

#### Registration
- `POST /api/auth/register/begin` - Start passkey registration
- `POST /api/auth/register/complete` - Complete passkey registration

#### Authentication
- `POST /api/auth/login/begin` - Start passkey authentication
- `POST /api/auth/login/complete` - Complete passkey authentication

#### Users
- `GET /api/auth/users` - List registered users

### Database

The application uses SQLite with Entity Framework Core. The database file (`passkeys.db`) is created automatically when you first run the application.

#### Database Schema

**Users Table:**
- `Id` - Primary key
- `Username` - Unique username
- `DisplayName` - User's display name
- `UserHandle` - FIDO2 user handle (binary)
- `CreatedAt` - Registration timestamp

**UserCredentials Table:**
- `Id` - Primary key
- `UserId` - Foreign key to Users
- `CredentialId` - FIDO2 credential ID (binary)
- `PublicKey` - FIDO2 public key (binary)
- `SignatureCounter` - FIDO2 signature counter
- `AAGUID` - Authenticator AAGUID
- `UserAgent` - Browser user agent
- `CredentialName` - Friendly name for the credential
- `CreatedAt` - Creation timestamp
- `LastUsed` - Last authentication timestamp

## Testing the Demo

1. **Start the application** with `dotnet run`
2. **Open** `http://localhost:5000` in your browser
3. **Register a new user** by:
   - Entering a username and display name
   - Clicking "Register with Passkey"
   - Following your browser's prompts to create a passkey
4. **Test authentication** by:
   - Entering the username and clicking "Login with Passkey"
   - Or clicking "Login with Any Passkey" for usernameless login

## Project Structure

```
SimplePasskeys/
├── Controllers/
│   └── AuthController.cs          # Main API controller
├── Data/
│   └── AppDbContext.cs           # Entity Framework context
├── Models/
│   ├── User.cs                   # User entity
│   └── UserCredential.cs         # Credential entity
├── wwwroot/
│   └── index.html               # Demo web page
├── Program.cs                   # Application startup
├── simplepasskeys.csproj       # Project file
└── README.md                   # This file
```

## Key Technologies

- **ASP.NET Core 9.0** - Web framework
- **Entity Framework Core** - ORM
- **SQLite** - Database
- **Swashbuckle** - API documentation
- **WebAuthn API** - Browser passkey support

## Limitations (Demo Only)

This implementation is simplified for demonstration purposes and lacks several security validations that would be required in production:

- ❌ No cryptographic verification of attestation responses
- ❌ No signature verification of assertion responses
- ❌ No challenge validation
- ❌ No origin validation
- ❌ No replay attack protection

For production use, implement proper FIDO2/WebAuthn validation using a library like [Fido2](https://github.com/passwordless-lib/fido2-net-lib).

## License

This project is provided as-is for educational purposes.