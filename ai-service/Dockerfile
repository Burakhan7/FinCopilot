FROM python:3.12-slim
WORKDIR /srv
COPY requirements.lock .
RUN pip install --no-cache-dir -r requirements.lock
COPY app ./app
COPY train ./train
COPY data ./data
# Model imajın içinde, kilitli scikit-learn sürümüyle eğitilir: eğitim ve servis aynı sürümü kullanır.
RUN python -m train.train
ENV AI_MODEL_PATH=/srv/models/categorizer.joblib
EXPOSE 8070
CMD ["uvicorn", "app.main:app", "--host", "0.0.0.0", "--port", "8070"]
