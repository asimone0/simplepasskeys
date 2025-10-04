# Production-Ready Passkeys API

A production-ready ASP.NET Core Web API implementation of passkey (WebAuthn) authentication using the Fido2.NetLib library, Entity Framework Core, and SQLite.

## ✅ Production-Ready Features

This implementation includes **real cryptographic validation** using the industry-standard [Fido2.NetLib](https://github.com/passwordless-lib/fido2-net-lib) library:
- ✅ **Real attestation verification** during registration
- ✅ **Real signature verification** during login  
- ✅ **CBOR parsing** of attestation objects
- ✅ **Public key extraction** and validation
- ✅ **Challenge verification** and replay attack prevention
- ✅ **Certificate validation** of authenticator attestations

## Architecture

This API uses a **stateless design** suitable for production REST APIs:
- **IMemoryCache** stores temporary challenge data instead of sessions
- **Fido2.NetLib** handles all cryptographic operations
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
3. **Trust the development certificate** (first time only):
   ```bash
   dotnet dev-certs https --trust
   ```
4. **Run** the application:
   ```bash
   # HTTPS (recommended for production-like testing)
   dotnet run --launch-profile https
   
   # Or just HTTP for simple development
   dotnet run --launch-profile http
   ```
5. **Open** your browser and navigate to:
   - **HTTPS**: `https://localhost:5001` (recommended)
   - **HTTP**: `http://localhost:5000`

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

#### Well-Known Resources
- `GET /.well-known/assetlinks.json` - Android App Links verification file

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
- **Fido2.NetLib 3.0.1** - Production-ready FIDO2/WebAuthn library
- **Entity Framework Core** - ORM
- **SQLite** - Database
- **Swashbuckle** - API documentation
- **WebAuthn API** - Browser passkey support

## Production Security Features

This implementation includes proper FIDO2/WebAuthn validation:

- ✅ **Cryptographic verification** of attestation responses
- ✅ **Signature verification** of assertion responses  
- ✅ **Challenge validation** and timeout handling
- ✅ **Origin validation** and CORS configuration
- ✅ **Replay attack protection** via challenge uniqueness
- ✅ **Public key extraction** from CBOR attestation objects
- ✅ **Certificate chain validation** for authenticator attestations

## License

This project is provided as-is for educational purposes.