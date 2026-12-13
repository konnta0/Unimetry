//! C ABI. Every exported function catches panics.
//! Pointers passed from C# are borrowed only for the duration of the call.

use crate::{guard, Core};

pub const ABI_VERSION: u32 = 1;

#[no_mangle]
pub extern "C" fn unimetry_abi_version() -> u32 {
    ABI_VERSION
}

#[no_mangle]
pub extern "C" fn unimetry_nop() -> i32 {
    unwrap_code(guard(|| Ok(0)))
}

#[no_mangle]
pub extern "C" fn unimetry_init() -> i32 {
    unwrap_code(guard(Core::init))
}

#[no_mangle]
pub extern "C" fn unimetry_shutdown() -> i32 {
    unwrap_code(guard(Core::shutdown))
}

#[no_mangle]
pub extern "C" fn unimetry_generation() -> u32 {
    Core::generation()
}

/// Registers a counter name and writes a non-zero id.
/// `name` is UTF-8 and is copied before the function returns.
#[no_mangle]
pub unsafe extern "C" fn unimetry_counter_register(
    name: *const u8,
    name_len: i32,
    out_id: *mut u32,
) -> i32 {
    unwrap_code(guard(|| {
        let name = borrow_name(name, name_len)?;
        if out_id.is_null() {
            return Err(crate::ERR_ARGUMENT);
        }
        let id = Core::register_counter(name)?;
        out_id.write(id);
        Ok(0)
    }))
}

#[no_mangle]
pub extern "C" fn unimetry_counter_add(id: u32, delta: f64) -> i32 {
    unwrap_code(guard(|| Core::add_counter(id, delta)))
}

#[no_mangle]
pub unsafe extern "C" fn unimetry_counter_read(id: u32, out_value: *mut f64) -> i32 {
    unwrap_code(guard(|| {
        if out_value.is_null() {
            return Err(crate::ERR_ARGUMENT);
        }
        let value = Core::read_counter(id)?;
        out_value.write(value);
        Ok(0)
    }))
}

/// Registers a span name and writes a non-zero id.
/// `name` is UTF-8 and is copied before the function returns.
#[no_mangle]
pub unsafe extern "C" fn unimetry_span_register(
    name: *const u8,
    name_len: i32,
    out_id: *mut u32,
) -> i32 {
    unwrap_code(guard(|| {
        let name = borrow_name(name, name_len)?;
        if out_id.is_null() {
            return Err(crate::ERR_ARGUMENT);
        }
        let id = Core::register_span(name)?;
        out_id.write(id);
        Ok(0)
    }))
}

/// Starts a span for a registered name and writes a non-zero handle.
/// The handle is the only span state C# needs to keep.
#[no_mangle]
pub unsafe extern "C" fn unimetry_span_begin(name_id: u32, out_handle: *mut u64) -> i32 {
    unwrap_code(guard(|| {
        if out_handle.is_null() {
            return Err(crate::ERR_ARGUMENT);
        }
        let handle = Core::begin_span(name_id)?;
        out_handle.write(handle);
        Ok(0)
    }))
}

#[no_mangle]
pub extern "C" fn unimetry_span_end(handle: u64) -> i32 {
    unwrap_code(guard(|| Core::end_span(handle)))
}

/// Allocations inside this library since the process started. Unity's allocator is not included.
#[no_mangle]
pub extern "C" fn unimetry_alloc_count() -> u64 {
    crate::alloc::allocation_count()
}

/// Bytes requested from this library's allocator since the process started.
#[no_mangle]
pub extern "C" fn unimetry_alloc_bytes() -> u64 {
    crate::alloc::allocation_bytes()
}

/// Frees inside this library since the process started.
#[no_mangle]
pub extern "C" fn unimetry_dealloc_count() -> u64 {
    crate::alloc::deallocation_count()
}

/// Bytes returned to this library's allocator since the process started.
#[no_mangle]
pub extern "C" fn unimetry_dealloc_bytes() -> u64 {
    crate::alloc::deallocation_bytes()
}

fn unwrap_code(result: Result<i32, i32>) -> i32 {
    match result {
        Ok(code) => code,
        Err(code) => code,
    }
}

unsafe fn borrow_name<'a>(name: *const u8, name_len: i32) -> Result<&'a str, i32> {
    if name.is_null() || name_len <= 0 || name_len > crate::MAX_NAME_LEN {
        return Err(crate::ERR_ARGUMENT);
    }
    let bytes = std::slice::from_raw_parts(name, name_len as usize);
    std::str::from_utf8(bytes).map_err(|_| crate::ERR_ARGUMENT)
}
