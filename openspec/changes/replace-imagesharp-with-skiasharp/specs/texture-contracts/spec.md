## MODIFIED Requirements

### Requirement: Texture JSON uses dedicated DTOs
Material and HDR routes SHALL return dedicated DTOs preserving every material field and HDR float value without exposing decoder records. Texture image decoding and PNG encoding SHALL preserve straight-alpha RGB values, alpha modes, and HDR companion scaling independently of the underlying image library, and SHALL reject invalid or truncated image data as unprocessable cache data.

#### Scenario: Texture inspection
- **WHEN** the admin requests material or HDR data
- **THEN** it consumes matching local DTOs and retains existing rendering behavior

#### Scenario: PNG image
- **WHEN** the PNG route is requested
- **THEN** its decoded pixels, alpha handling, source-alpha masking, and texture metadata headers match the pre-migration baseline, and its ETag version prefix reflects the updated PNG encoder

#### Scenario: Unpremultiplied alpha and HDR companion preservation
- **WHEN** a texture or HDR companion image contains transparent or partially transparent pixels
- **THEN** decoded RGB channels remain unpremultiplied so opaque mode (`alphaMode = 0`) and HDR companion low-12-bit scaling preserve original channel values

#### Scenario: Corrupt or truncated texture image
- **WHEN** texture or HDR image decoding encounters unsupported, corrupt, or incomplete input
- **THEN** decoding fails with `InvalidDataException` and the HTTP endpoint responds with status `422 Unprocessable Entity`
