fn main() {
    if std::env::var("CARGO_CFG_TARGET_OS").as_deref() == Ok("macos") {
        println!("cargo:rustc-cdylib-link-arg=-Wl,-install_name,@rpath/libunimetry_core.dylib");
    }
    let manifest_dir = std::env::var("CARGO_MANIFEST_DIR").unwrap();
    let out = std::path::Path::new(&manifest_dir)
        .join("../../samples/UnitySample/Assets/NativeCorePoC/NativeMethods.g.cs");
    if let Some(parent) = out.parent() {
        std::fs::create_dir_all(parent).unwrap();
    }

    csbindgen::Builder::default()
        .input_extern_file("src/ffi.rs")
        .csharp_dll_name("unimetry_core")
        // iOS links the library into the app binary, so the player resolves the symbols in-process.
        .csharp_dll_name_if("UNITY_IOS && !UNITY_EDITOR", "__Internal")
        .csharp_namespace("Unimetry.NativeCore")
        .csharp_class_name("NativeMethods")
        .csharp_class_accessibility("internal")
        .generate_csharp_file(out)
        .unwrap();

    println!("cargo:rerun-if-changed=src/ffi.rs");
}
