# **Documento de Arquitectura y Diseño Técnica: Duelo 3D Multijugador LAN**

## **Arquitectura de Comunicación Hardware y Red**

* **Pistola 1 $\\rightarrow$ (Bluetooth) $\\rightarrow$ PC 1 (Host / Servidor)**  
* **Pistola 2 $\\rightarrow$ (Bluetooth) $\\rightarrow$ PC 2 (Cliente)**  
* **PC 1 $\\leftrightarrow$ PC 2 $\\rightarrow$ (Conexión Red Local \- LAN vía Unity Netcode / Mirror / Sockets)**

## **Fase 1: Configuración Hardware y Comunicación Bluetooth**

1. **Microcontrolador Independiente: Cada ordenador se empareja exclusivamente con su propia pistola (ESP32 o módulo HC-05).**  
2. **Envío de Datos Simplificado: Transmisión de señal digital al presionar el gatillo (TRIGGER o P\_SHOT). El rol del jugador (P1 o P2) lo determina el puesto en la red, eliminando la necesidad de diferenciar hardware.**  
3. **Alimentación Local: Batería LiPo (3.7V o 9V) integrada en el chasis de cada pistola con circuito *Debounce* por hardware/software (10–50 ms).**

## **Fase 2: Conexión Bluetooth Local \+ Capa de Red (Unity)**

1. **Lectura Serial Local: Asíncrona (vía hilos/Thread) del puerto COM local mediante System.IO.Ports para no bloquear el *Main Thread* de Unity.**  
2. **Integración de Red LAN:**  
   * **PC 1 (Host): Inicia la sesión de red, maneja la simulación física/lógica y escucha el puerto COM de su pistola local.**  
   * **PC 2 (Cliente): Se conecta a la IP local del Host y transmite los eventos de su puerto COM local mediante mensajes/RPCs de red.**  
3. **Métrica de Latencia: Verificar que la latencia combinada (Bluetooth local \+ LAN UDP) sea inferior a 25–30 ms.**

## **Fase 3: Entorno 3D, Perspectiva Cara a Cara y Sincronización Visual**

### **1\. Modelado e Iluminación 3D**

* **Escenario 3D: Un entorno de duelo clásico (pueblo del lejano oeste, arena futurista, etc.) renderizado completamente en 3D.**  
* **Avatares / Personajes 3D: Dos modelos 3D (Jugador 1 y Jugador 2\) equipados con *rigs* de animación completos (Walking, Idle, Draw/Shoot, Hit/Death, Defeat/Victory).**

### **2\. Sistema de Cámaras "Cara a Cara" (Perspective & Viewports)**

* **PC 1 (Visión de P1): La cámara se ubica detrás del personaje P1 (3ra persona hombro) o en sus ojos (1ra persona), mirando directamente de frente al modelo 3D de P2.**  
* **PC 2 (Visión de P2): La cámara se ubica detrás de P2 (o en sus ojos), mirando de frente al modelo 3D de P1.**  
* **Resultado: Ambos jugadores se miran cara a cara a través de sus respectivas pantallas durante todo el enfrentamiento.**

      **\[ CÁMARA PC 1 \]                              \[ CÁMARA PC 2 \]**  
              **↓                                            ↓**  
      **(Modelo 3D P1)  ─── ── ── \[ CARA A CARA \] ── ── ───  (Modelo 3D P2)**  
     **\[Espalda a Espalda\] ──────────(Avanzan)──────────\> \[Se Delinean\]**

### **3\. UI Sincronizada en Pantalla (Overlay 2D/3D)**

* **Lobby de Red Local:**  
  * **PC 1 (Host): "Pistola Local: Conectada" | "Esperando Jugador 2..."**  
  * **PC 2 (Cliente): "Pistola Local: Conectada" | Campo para ingresar IP del Host.**  
* **Estados de Juego (NetworkVariables / SyncVars):**  
  * **Fase 1: "¡De espaldas\!" (Los personajes se colocan espalda con espalda en el centro del escenario 3D).**  
  * **Fase 2: "Caminando..." (Los personajes caminan alejándose en dirección opuesta mientras las cámaras siguen su trayectoria).**  
  * **Fase 3: "¡DISPARAN\!" (Aviso en pantalla \+ cambio de estado en red para permitir el disparo).**  
* **Marcador Global: Sincronizado en tiempo real en la UI de ambas pantallas.**

## **Fase 4: Sistema de Animaciones 3D y Lógica de Duelo Sincronizada**

### **1\. Secuencia de Animaciones por Fases (Animator Controller / NetworkAnimator)**

| Fase del Duelo | Estado de Animación | Descripción Visual / Movimiento 3D |
| :---- | :---- | :---- |
| **Fase 1: Preparación** | **Anim\_BackToBack** | **Personajes 3D posicionados espalda con espalda, mano cerca de la holster/funda.** |
| **Fase 2: Conteo/Pasos** | **Anim\_WalkingAway** | **Ambos avatares caminan hacia adelante en direcciones opuestas (sincronizado por red mediante raíz de movimiento o *Root Motion*).** |
| **Fase 3: La Señal** | **Anim\_Turn\_Ready** | **Al activarse "¡DISPARAN\!", los personajes giran rápidamente 180° para quedar cara a cara apuntándose.** |
| **Fase 4A: Disparo Ganador** | **Anim\_FastDraw\_Shoot** | **El jugador que dispara primero: Su avatar 3D desenfunda, apunta y dispara instantáneamente, generando destello (*Muzzle Flash*) y proyección de disparo en 3D.** |
| **Fase 4B: Reacción Impacto** | **Anim\_GetShot\_Death** | **El jugador perdedor / que recibió el disparo: Su avatar ejecuta una animación de impacto/caída en 3D (*Ragdoll* o animación de caída al suelo).** |
| **Fase Falsa Alarma** | **Anim\_Foul\_Disqualified** | **Si un jugador dispara antes de tiempo, su avatar comete una falta (ej. tropiezo o desenfunde fallido), otorgando la victoria automática al oponente.** |

### **2\. Autoridad del Servidor y Prevención de Trampas (Host GameManager)**

* **Control de Tiempos: El Host genera un temporizador aleatorio (3 a 6 segundos). Al vencer, transmite un ClientRpc a ambos PCs registrando el timestamp $T\_{\\text{draw}}$.**  
* **Animación de Giro y Disparo:**  
  * **Al enviar el RPC "¡DISPARAN\!", se dispara la transición de animación a Turn\_Ready en ambos clientes de forma simultánea.**  
* **Determinación del Ganador por Timestamp:**  
  * **Cada PC registra el momento exacto en que el sensor de la pistola detecta la pulsación física.**  
  * **El paquete con la marca de tiempo se envía al Host (vía ServerRpc). El Host compara marcas de tiempo sincronizadas o el orden de recepción UDP para declarar el ganador.**

## **Fase 5: Audio e Inmersión Distribuida**

1. **Audio Local e Impacto Visual:**  
   * **Audio Local Instantáneo: Al presionar el gatillo, el sonido del disparo suena en menos de 5 ms en las bocinas locales del ordenador del jugador (Feedback háptico y sonoro inmediato).**  
   * **Efectos 3D Distribuidos: El Host sincroniza el sonido del disparo del rival y los efectos de entorno en espacio 3D (Audio Posicional / Spatial Audio).**  
2. **Feedback Visual por Rol:**  
   * **Pantalla de Victoria: Iluminación en tono cálido/dorado, animación 3D del personaje propio haciendo una pose de victoria (Anim\_Victory).**  
   * **Pantalla de Derrota: Pantalla se tiñe ligeramente de rojo/viñeta, animación del personaje propio caído o derrotado.**  
   * **UI Final: Botón de "Siguiente Ronda / Revancha" sincronizado en ambas pantallas.**

## **Fase 6: Calibración, Sincronización 3D y Pruebas**

1. **Sincronización de Animaciones por Red (NetworkAnimator):**  
   * **Configurar NetworkAnimator en Unity Netcode / Mirror para garantizar que el giro, disparo y caída del personaje 3D ocurran en el mismo frame exacto en las dos pantallas.**  
2. **Medición de Latencia y Compensation:**  
   * **Calcular el RTT de la red local. Aplicar técnicas de predicción en el cliente para que el inicio de la animación de disparo local empiece inmediatamente sin esperar la respuesta del servidor, corrigiendo la posición si se registra falta.**  
3. **Prueba de Rendimiento Hilo Serial / Hilo Principal:**  
   * **Validar que la lectura continua por el puerto COM (Bluetooth) se ejecute en un hilo separado (System.Threading.Thread), entregando los eventos al *Main Thread* de Unity mediante colas de mensajes (ConcurrentQueue) para evitar caídas de fotogramas (FPS) en el renderizado 3D.**

