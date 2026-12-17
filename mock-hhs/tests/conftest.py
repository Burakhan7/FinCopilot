"""Test ortamı: bütün test modüllerinden önce yüklenir.

Veritabanı adresi uygulama (`app.config`) içe aktarılmadan önce atanmalı; aksi halde testler geliştirme veritabanına
(`mock_hhs.db`) yazar. Bu yüzden test modüllerine değil buraya konur.
"""
import os
import tempfile

os.environ["MOCK_HHS_DATABASE_URL"] = f"sqlite:///{os.path.join(tempfile.mkdtemp(), 'test.db')}"
os.environ["MOCK_HHS_EVENT_LOOP"] = "0"  # testlerde olay döngüsünü elle çalıştırıyoruz
