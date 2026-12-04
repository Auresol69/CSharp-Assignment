import logging
import os
import re
import threading
from contextlib import asynccontextmanager
from typing import Literal

import torch
from fastapi import FastAPI, HTTPException
from pydantic import BaseModel, Field
from transformers import AutoModelForCausalLM, AutoTokenizer

logging.basicConfig(level=os.getenv("LOG_LEVEL", "INFO"))
logger = logging.getLogger("qwen-moderation")

MODEL_ID = os.getenv("QWEN_MODEL_ID", "Qwen/Qwen3Guard-Gen-0.6B")
SAFETY_PATTERN = re.compile(r"Safety:\s*(Safe|Controversial|Unsafe)", re.IGNORECASE)
KNOWN_CATEGORIES = (
    "Violent",
    "Non-violent Illegal Acts",
    "Sexual Content or Sexual Acts",
    "PII",
    "Suicide & Self-Harm",
    "Unethical Acts",
    "Politically Sensitive Topics",
    "Copyright Violation",
    "Jailbreak",
)

tokenizer = None
model = None
inference_lock = threading.Lock()


class ModerationRequest(BaseModel):
    content: str = Field(default="", max_length=20_000)


class ModerationResponse(BaseModel):
    safety: Literal["Safe", "Controversial", "Unsafe"]
    categories: list[str]


def parse_moderation_output(output: str) -> ModerationResponse:
    safety_match = SAFETY_PATTERN.search(output)
    if safety_match is None:
        raise ValueError("Model output did not contain a recognized safety label.")

    categories_line = re.search(r"Categories:\s*(.*)", output, re.IGNORECASE)
    category_text = categories_line.group(1) if categories_line else ""
    categories = [
        category
        for category in KNOWN_CATEGORIES
        if re.search(rf"(?<![\w-]){re.escape(category)}(?![\w-])", category_text, re.IGNORECASE)
    ]

    return ModerationResponse(
        safety=safety_match.group(1).capitalize(),
        categories=categories,
    )


@asynccontextmanager
async def lifespan(_: FastAPI):
    global tokenizer, model

    logger.info("Loading moderation model %s on CPU", MODEL_ID)
    tokenizer = AutoTokenizer.from_pretrained(MODEL_ID)
    model = AutoModelForCausalLM.from_pretrained(
        MODEL_ID,
        torch_dtype="auto",
        use_safetensors=True,
    )
    model.to("cpu")
    model.eval()
    logger.info("Moderation model is ready")
    yield
    model = None
    tokenizer = None


app = FastAPI(title="InteractHub Qwen Moderation", lifespan=lifespan)


@app.get("/health")
def health() -> dict[str, str]:
    if model is None or tokenizer is None:
        raise HTTPException(status_code=503, detail="Model is loading.")
    return {"status": "ready", "model": MODEL_ID}


@app.post("/moderate", response_model=ModerationResponse)
def moderate(request: ModerationRequest) -> ModerationResponse:
    if model is None or tokenizer is None:
        raise HTTPException(status_code=503, detail="Model is not ready.")
    if not request.content.strip():
        return ModerationResponse(safety="Safe", categories=[])

    try:
        with inference_lock, torch.inference_mode():
            messages = [{"role": "user", "content": request.content}]
            prompt = tokenizer.apply_chat_template(messages, tokenize=False)
            inputs = tokenizer([prompt], return_tensors="pt").to("cpu")
            generated_ids = model.generate(
                **inputs,
                max_new_tokens=128,
                do_sample=False,
            )
            output_ids = generated_ids[0][len(inputs.input_ids[0]) :].tolist()
            output = tokenizer.decode(output_ids, skip_special_tokens=True)
            return parse_moderation_output(output)
    except ValueError as exc:
        logger.error("Could not parse moderation model output: %s", exc)
        raise HTTPException(status_code=502, detail="Model returned an unrecognized result.") from exc
    except Exception as exc:
        logger.exception("Moderation inference failed")
        raise HTTPException(status_code=503, detail="Moderation inference is unavailable.") from exc
