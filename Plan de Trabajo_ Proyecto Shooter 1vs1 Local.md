# **Plan de Desarrollo: Shooter 1vs1 Local Network**

## **1\. Resumen del Proyecto**

Desarrollo de un videojuego shooter 1vs1 multijugador en red local (LAN). El objetivo es maximizar la puntuación en partidas de 1 minuto de duración. El sistema de puntuación es dinámico según la zona de impacto, con muerte instantánea (one-shot, one-kill). Se implementará un sistema de ranking global para registrar el rendimiento de los usuarios.

## **2\. Mecánicas Principales**

> * **Modo de Juego:** 1vs1 en red local (cliente-servidor).  
> * **Condición de Muerte:** Muerte instantánea con cualquier impacto (one-shot, one-kill).  
> * **Sistema de Puntuación:**

| Zona de Impacto | Puntos Otorgados   |
| :---- | :---- |
| Cabeza | 100 pts |
| Pecho | 15 pts |
| Pierna | 20 pts |

> * **Duración de Partida:** 60 segundos por ronda.

## **3\. Sistema de Usuarios y Ranking**

> * **Registro:** Los jugadores deben ingresar un nombre de usuario único antes de iniciar la partida.  
> * **Ranking Global:** Base de datos centralizada que acumula los puntos obtenidos en todas las sesiones de juego de cada usuario identificado.

## **4\. Etapas de Desarrollo**

> 1. **Fase 1: Prototipado (Networking)**  
   * Configuración de la conexión LAN entre dos instancias del juego.  
   * Implementación de la sincronización de posiciones y estados de jugador.  
> 2. **Fase 2: Mecánicas de Combate**  
   * Implementación de raycasting para detección de impactos.  
   * Sistema de zonas de daño (Headshot/Chest/Legs) y lógica de muerte instantánea.  
> 3. **Fase 3: Game Loop y Puntuación**  
   * Temporizador de 60 segundos y visualización de puntuación en tiempo real.  
   * Lógica de fin de partida y declaración del ganador.  
> 4. **Fase 4: Backend y Ranking**  
   * Creación del sistema de registro de usuarios.  
   * Integración con base de datos para persistencia de puntos en el ranking global.

## **5\. Requerimientos Técnicos**

> * Motor de juego (Unity sugerido por experiencia previa en el desarrollo de *Corredor de Posta*).  
> * Lenguaje de programación: C\#.  
> * Solución de red: Mirror o Netcode for GameObjects para la comunicación local.  
> * Persistencia: Base de datos ligera (SQLite o servidor remoto simple) para el ranking global.