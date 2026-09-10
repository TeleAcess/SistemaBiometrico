# TeleAccess

Sistema inteligente de control de acceso biométrico mediante reconocimiento facial, desarrollado para ejecutarse localmente sobre NVIDIA Jetson Orin Nano.

## Funcionalidades

- Reconocimiento facial en tiempo real.
- Identificación de usuarios autorizados.
- Detección de liveness / anti-spoofing.
- Control automático de cerradura electrónica.
- Registro de accesos e intentos no autorizados.
- Gestión de usuarios biométricos.
- Dashboard administrativo.
- Historial con filtros por usuario y rango de fechas.
- Reportes y monitoreo del sistema.
- Interfaz responsive para operación local.

## Arquitectura

```text
Cámara
  │
  ▼
FastAPI / Motor biométrico
  │
  ▼
ASP.NET Core Minimal API (.NET 10)
  ├── SQLite
  ├── Auditoría de accesos
  ├── Control ESP32 / cerradura
  └── JWT
  │
  ▼
Blazor WebAssembly
  │
  ▼
Nginx
```

## Tecnologías principales

- NVIDIA Jetson Orin Nano
- Python
- OpenCV
- TensorRT
- FastAPI
- ASP.NET Core Minimal API
- .NET 10
- Blazor WebAssembly
- Entity Framework Core
- SQLite
- Nginx
- ESP32

## Seguridad

El sistema funciona de forma local y utiliza autenticación JWT, detección anti-spoofing y control físico de acceso.

> No almacenar secretos, claves JWT, credenciales o archivos `.env` dentro del repositorio.

## Estado

Proyecto en desarrollo activo.

Actualmente se encuentran integrados el reconocimiento facial, control de acceso, dashboard web, gestión biométrica, historial filtrable y operación responsive para terminal 1024x600.
