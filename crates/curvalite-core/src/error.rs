//! Errors, in words for the user.

/// Something that could not be done, in a sentence the user can understand.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Error(pub String);

/// The result of something that can fail.
pub type Result<T> = std::result::Result<T, Error>;

impl Error {
    /// An error with this text.
    pub fn new(text: impl Into<String>) -> Error {
        Error(text.into())
    }
}

impl std::fmt::Display for Error {
    fn fmt(&self, f: &mut std::fmt::Formatter<'_>) -> std::fmt::Result {
        f.write_str(&self.0)
    }
}

impl std::error::Error for Error {}

impl From<opo_engine::Error> for Error {
    fn from(e: opo_engine::Error) -> Error {
        Error(e.0)
    }
}
