"""FinCopilot ai-service: işlem kategorizasyonu (ML + isteğe bağlı LLM yedeği).

    uvicorn app.main:app --port 8070
"""
from __future__ import annotations

import logging
import secrets
from contextlib import asynccontextmanager

from fastapi import Depends, FastAPI, Header, Request
from fastapi.responses import JSONResponse

from . import llm_fallback
from .categorizer import categorize
from .config import Settings
from .model import CategoryModel, ModelNotLoaded
from .schemas import CategorizeRequest, CategorizeResponse

log = logging.getLogger("ai-service")


class ApiError(Exception):
    def __init__(self, status: int, error: str, message: str):
        self.status, self.error, self.message = status, error, message


@asynccontextmanager
async def lifespan(app: FastAPI):
    settings = Settings.from_env()
    app.state.settings = settings
    app.state.llm = llm_fallback.build(settings)
    try:
        app.state.model = CategoryModel.load(settings.model_path)
        app.state.model_error = None
        log.info("Model yüklendi: %s", app.state.model.version)
    except ModelNotLoaded as exc:
        # Servis ayakta kalır: /health durumu gösterir, /categorize 503 döner.
        app.state.model, app.state.model_error = None, str(exc)
        log.error("%s", exc)
    yield


app = FastAPI(title="FinCopilot ai-service", version="1.0", lifespan=lifespan)


@app.exception_handler(ApiError)
async def api_error(_: Request, exc: ApiError):
    return JSONResponse(status_code=exc.status, content={"error": exc.error, "message": exc.message})


def require_key(request: Request, x_service_key: str | None = Header(default=None)) -> None:
    expected = request.app.state.settings.service_key
    if not x_service_key or not secrets.compare_digest(x_service_key.encode(), expected.encode()):
        raise ApiError(401, "invalid_service_key", "X-Service-Key eksik ya da hatalı.")


@app.get("/health")
def health(request: Request):
    state = request.app.state
    return {
        "status": "ok" if state.model else "degraded",
        "modelVersion": state.model.version if state.model else None,
        "modelError": state.model_error,
        "llmEnabled": state.llm.enabled,
        "mlThreshold": state.settings.ml_threshold,
    }


@app.post("/categorize", response_model=CategorizeResponse, dependencies=[Depends(require_key)])
def categorize_endpoint(body: CategorizeRequest, request: Request) -> CategorizeResponse:
    # Senkron uç: LLM çağrısı bloklayıcı, FastAPI bunu iş parçacığı havuzunda çalıştırır.
    state = request.app.state
    if state.model is None:
        raise ApiError(503, "model_not_loaded", state.model_error or "Model yüklenemedi.")
    items = categorize(body.items, state.model, state.llm, state.settings.ml_threshold)
    return CategorizeResponse(modelVersion=state.model.version, items=items)
