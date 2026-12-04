# Included by every proxied location: nginx inherits proxy_set_header only when a location sets none itself.
# Never pass a client-supplied X-Forwarded-For through: the API trusts this proxy only (ForwardedHeaders:KnownProxies).
proxy_set_header Host              $host;
proxy_set_header X-Forwarded-For   $remote_addr;
proxy_set_header X-Forwarded-Proto https;
proxy_set_header X-Forwarded-Host  $host;
