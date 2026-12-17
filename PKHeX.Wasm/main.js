import { dotnet } from './_framework/dotnet.js';

export async function initPKHeX() {
    const { getAssemblyExports, getConfig } = await dotnet
        .withDiagnosticTracing(false)
        .create();

    const config = getConfig();
    const exports = await getAssemblyExports(config.mainAssemblyName);
    return exports.PKHeX.Wasm.Program;
}
