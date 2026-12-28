using LiteVerify.Generated;
using LiteVerify.TestingPlatform;

return await LiteVerifyApplication.RunAsync(args, static builder =>
{
    builder.AddGeneratedManifest();
}).ConfigureAwait(false);
