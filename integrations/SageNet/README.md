# SageNet integration

Copy `SageStackController.cs` into the existing `SageNet.Api/Controllers` folder. Apply `sagestack.sql` to the PostgreSQL database used by SageNet's DataContext, using a role that owns the tables or grants the API role schema usage and table read/write access. Publish the SageNet server with the new controller and allow the SageStack origin in its existing CORS policy.

The browser uses the configured SageNet base URL and bearer token. The controller derives the owner from the authenticated user. Joining checks the seat count and started state in the same update that reserves the seat. Deck updates and deletes check the owner's ID and the last revision returned to the editor.
