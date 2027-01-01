use reqwest::ClientBuilder;

// reqwest is built without a default crypto provider and panics on the first client when none is
// installed. The updater installs the same one, but only once it checks for updates.
pub fn client_builder() -> ClientBuilder {
    if rustls::crypto::CryptoProvider::get_default().is_none() {
        // rustls deprecates ring only for lacking post-quantum key exchange; aws-lc-rs would be a new dependency.
        #[allow(deprecated)]
        let provider = rustls::crypto::ring::default_provider();
        let _ = provider.install_default();
    }
    reqwest::Client::builder()
}
