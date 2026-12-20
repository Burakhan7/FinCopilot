# İki hedef (MODEL_KIND):
#   docker build --target tfidf -t fincopilot-ai:tfidf .   # CI ve E2E: TF-IDF modeli imaj kurulurken işlemcide eğitilir
#   docker build -t fincopilot-ai .                         # varsayılan (berturk): önceden eğitilmiş models/berturk kopyalanır
# Servis internete çıkmaz: model ve tokenizer imajın içinde.
FROM python:3.12-slim AS base
WORKDIR /srv
COPY requirements.lock .
RUN pip install --no-cache-dir -r requirements.lock
COPY app ./app
ENV HF_HUB_OFFLINE=1
EXPOSE 8070
CMD ["uvicorn", "app.main:app", "--host", "0.0.0.0", "--port", "8070"]

FROM base AS tfidf
# Eğitim verisi git'te (sentetik + bir kerelik işyeri adları); model kalitesini değil sözleşmeyi sınamak için.
COPY train ./train
COPY data/labels_synthetic.csv data/augment_names.csv ./data/
RUN python -m train.train --tag ci --out models/categorizer.joblib
ENV MODEL_KIND=tfidf AI_MODEL_PATH=/srv/models/categorizer.joblib

FROM base AS berturk
# Model önceden eğitilir (ekran kartı gerekir): python -m train.train_bert
COPY models/berturk ./models/berturk
ENV MODEL_KIND=berturk AI_MODEL_PATH=/srv/models/berturk
