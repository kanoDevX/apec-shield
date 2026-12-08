# APEC Shield AI service (AI prompt 01). Internal only: listens on the private "ai" Docker network, never published.
FROM ghcr.io/astral-sh/uv:0.11 AS uv

FROM python:3.13-slim AS build
COPY --from=uv /uv /bin/uv
ENV UV_COMPILE_BYTECODE=1 UV_LINK_MODE=copy UV_PYTHON_DOWNLOADS=never
WORKDIR /srv
COPY pyproject.toml uv.lock .python-version ./
# Locked, production dependencies only; fails if uv.lock does not match pyproject.toml.
RUN uv sync --locked --no-dev --no-install-project
COPY app ./app

FROM python:3.13-slim AS runtime
ENV PYTHONDONTWRITEBYTECODE=1 PYTHONUNBUFFERED=1 PATH="/srv/.venv/bin:$PATH" TMPDIR=/tmp
RUN groupadd --system --gid 10001 ai && useradd --system --uid 10001 --gid ai --no-create-home --shell /usr/sbin/nologin ai
WORKDIR /srv
COPY --from=build --chown=root:root /srv/.venv ./.venv
COPY --from=build --chown=root:root /srv/app ./app
USER 10001:10001
EXPOSE 8000
HEALTHCHECK --interval=30s --timeout=3s --start-period=10s --retries=3 \
  CMD ["python", "-c", "import urllib.request,sys; sys.exit(0 if urllib.request.urlopen('http://127.0.0.1:8000/health', timeout=2).status == 200 else 1)"]
CMD ["uvicorn", "--factory", "app.main:create_app", "--host", "0.0.0.0", "--port", "8000", \
     "--workers", "1", "--no-access-log", "--no-server-header", "--no-proxy-headers", "--limit-concurrency", "64", "--timeout-keep-alive", "5"]
