FROM python:3.12-slim
WORKDIR /srv
COPY requirements.lock .
RUN pip install --no-cache-dir -r requirements.lock
COPY app ./app
# Model önceden eğitilir (ekran kartı gerekir) ve imaja kopyalanır: python -m train.train_bert
COPY models/berturk ./models/berturk
ENV AI_MODEL_PATH=/srv/models/berturk
# Servis internete çıkmaz: model ve tokenizer imajın içinde.
ENV HF_HUB_OFFLINE=1
EXPOSE 8070
CMD ["uvicorn", "app.main:app", "--host", "0.0.0.0", "--port", "8070"]
