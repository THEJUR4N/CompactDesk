# CompactDesk
Inspector experimental de procesos y uso de recursos de Windows. Agrupa procesos de aplicaciones, muestra memoria privada y estimaciones de consumo, clasifica funciones conocidas mediante reglas y ayuda a revisar qué ajustes de cada aplicación podrían ser prescindibles.

## Compilar
Windows 10/11 con .NET Framework 4.8, Windows PowerShell y Python 3 (solo para generar el icono). Desde PowerShell, en este repositorio:

```powershell
.uild.ps1
.uild\CompactDesk.exe
```

Pruebas sintéticas: `.uild.ps1 -Test`. No necesitan desinstalar aplicaciones reales.

## Seguridad y límites
No es un compresor de RAM ni desactiva a la fuerza procesos o hilos. La selección solo sirve para revisar funciones; usa controles oficiales y reversibles dentro de cada aplicación. Los roles se infieren de información del proceso y pueden ser incorrectos o desconocidos. No se garantiza el ahorro de memoria. No compartas informes locales que contengan información de procesos.

## Autoría
Proyecto personal de JUR4N (concepto, requisitos, dirección, diseño funcional y validación); código e implementación desarrollados con asistencia de IA mediante ChatGPT. Aplicación experimental e independiente, sin garantía. Véase [NOTICE](NOTICE.md).
