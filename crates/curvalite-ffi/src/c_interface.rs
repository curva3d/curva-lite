//! The two functions C# calls. This is the only module with `unsafe` code.
#![allow(unsafe_code)]

use std::panic::{AssertUnwindSafe, catch_unwind};

use crate::requests::{answer, failure};

/// UTF-8 text that belongs to Rust. Give it back to [`curvalite_free`] exactly once.
#[repr(C)]
#[derive(Debug)]
pub struct CurvaliteText {
    /// The first byte. There is no zero at the end.
    pub data: *mut u8,
    /// The number of bytes.
    pub length: usize,
}

impl CurvaliteText {
    fn new(text: String) -> CurvaliteText {
        let bytes: Box<[u8]> = text.into_bytes().into_boxed_slice();
        let length = bytes.len();
        CurvaliteText {
            data: Box::into_raw(bytes).cast(),
            length,
        }
    }
}

/// Answer a request. The request and the answer are JSON in UTF-8. The answer is always text:
/// `{"ok": ...}` or `{"error": "..."}`. It may be called from any thread.
///
/// # Safety
///
/// `request` must be null or point to `length` bytes that do not change during the call.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn curvalite_call(request: *const u8, length: usize) -> CurvaliteText {
    // A panic must not reach Rhino, which would close with the user's work.
    let made = catch_unwind(AssertUnwindSafe(|| {
        let bytes = if request.is_null() {
            &[]
        } else {
            // SAFETY: the caller promises `length` readable bytes.
            unsafe { std::slice::from_raw_parts(request, length) }
        };
        answer(bytes)
    }));
    CurvaliteText::new(made.unwrap_or_else(|_| {
        failure("Something went wrong inside Curva Lite. Nothing was changed. Please report this.")
    }))
}

/// Give back an answer of [`curvalite_call`].
///
/// # Safety
///
/// `text` must come from [`curvalite_call`] and must not be used afterwards.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn curvalite_free(text: CurvaliteText) {
    if !text.data.is_null() {
        let bytes = std::ptr::slice_from_raw_parts_mut(text.data, text.length);
        // SAFETY: `curvalite_call` made this from a box of the same length.
        drop(unsafe { Box::from_raw(bytes) });
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    fn call(request: &[u8]) -> String {
        // SAFETY: the request is a live slice, and the answer is read before it is freed.
        unsafe {
            let text = curvalite_call(request.as_ptr(), request.len());
            let copy = std::slice::from_raw_parts(text.data, text.length).to_vec();
            curvalite_free(text);
            String::from_utf8(copy).unwrap()
        }
    }

    #[test]
    fn nonsense_gives_an_error() {
        for request in [&b""[..], b"{", b"\xff\xfe", b"[1]", br#"{"do":"fly"}"#] {
            assert!(call(request).starts_with(r#"{"error":"#));
        }
    }

    #[test]
    fn no_request_gives_an_error() {
        // SAFETY: a null request is allowed.
        unsafe {
            let text = curvalite_call(std::ptr::null(), 5);
            assert!(text.length > 0);
            curvalite_free(text);
        }
    }

    #[test]
    fn the_starting_values_are_given() {
        let text = call(br#"{"do":"defaults"}"#);
        assert!(text.contains(r#""style":"Generic 300 mm""#), "{text}");
    }
}
