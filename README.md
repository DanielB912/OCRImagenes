# OCR de Imágenes – Verificación de Facturas y Notas

Este proyecto fue desarrollado como práctica para **procesar un lote de imágenes con OCR** (reconocimiento óptico de caracteres).  
El objetivo es extraer montos de facturas o calificaciones de notas y verificar que los cálculos (sumatorias o promedios) sean correctos.

INTEGRANTES: Daniel Henry Balderrama Alba y Luis Fernando Guzmán Oporto
---

## 🚀 Proceso de Desarrollo

### 1. Primer intento: Google Cloud Vision API
- Inicialmente, se implementó el proyecto con **Google Cloud Vision**.
- Se configuró el **service account** y las credenciales en JSON.
- El programa lograba conectarse, pero la API devolvía error:

This API method requires billing to be enabled.

👉 Esto se debe a que **Google Vision requiere habilitar facturación** incluso para pruebas, lo cual bloqueó el avance.

---

### 2. Migración a Tesseract OCR
Para evitar la dependencia de facturación, se decidió migrar a **Tesseract OCR**, un motor OCR libre y gratuito.

Pasos realizados:
1. Se instaló Tesseract en Windows (`C:\Program Files\Tesseract-OCR`).
2. Se integró el wrapper `Tesseract` en el proyecto .NET:
   dotnet add package Tesseract
3. Se copió la carpeta `tessdata` (con `eng.traineddata`) dentro del proyecto.
4. Se adaptó el código para:
   - Extraer texto con Tesseract.
   - Detectar números con regex (`\d+[.,]\d{2}`).
   - Verificar si el **total declarado** coincide con la **suma de ítems** (facturas).
   - Verificar si el **promedio declarado** coincide con las **notas listadas** (notas).

---

## 📂 Estructura del Proyecto

PracticaImágenes/
│
├── LoteOcrVerificador/     # Proyecto principal .NET
│   ├── Program.cs          # Código principal (OCR + verificadores)
│   ├── imgs/               # Carpeta con imágenes de prueba
│   └── tessdata/           # Archivos de idioma para Tesseract
│
└── README.md               # Este documento

---

## 🛠️ Uso

1. Clonar el repositorio:
   git clone https://github.com/DanielB912/OCRImagenes.git
   cd OCRImagenes/LoteOcrVerificador

2. Ejecutar el proyecto con imágenes de facturas:
   dotnet run -- ./imgs factura 0.05

3. O bien, para imágenes de notas:
   dotnet run -- ./imgs notas 0.05

---

## 📊 Resultados

El programa genera un archivo `resultado.csv` en la carpeta de imágenes, con la siguiente estructura:

Archivo,Estado,Mensaje,Declarado,Calculado
(Ejemplo)
imagen4.jpg,OK,TOTAL correcto,28.00,28.00

---

## ✅ Conclusiones
- **Google Cloud Vision API** ofrecía mayor precisión, pero quedó descartado al exigir facturación.  
- **Tesseract OCR** permitió completar el proyecto con éxito, integrándose en .NET sin costos adicionales.  
- El sistema ahora puede **procesar facturas y notas automáticamente** y validar que los cálculos impresos sean correctos.
