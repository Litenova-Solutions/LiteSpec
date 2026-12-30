using LiteVerify.Generated;
using LiteVerify.TestingPlatform;
using LiteVerify.Theorems.Z3;

return await LiteVerifyApplication.RunAsync(args, static builder =>
{
    builder
        .AddGeneratedManifest()
        .UseZ3();
}).ConfigureAwait(false);
