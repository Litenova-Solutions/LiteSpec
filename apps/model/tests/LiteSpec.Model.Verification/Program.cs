using LiteVerify.Generated;
using LiteVerify.TestingPlatform;

return await LiteVerifyApplication.RunAsync(args, builder =>
{
    builder.AddGeneratedManifest();
}).ConfigureAwait(false);
