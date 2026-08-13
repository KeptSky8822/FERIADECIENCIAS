

**Nombre del proyecto:** 

**Definir de qué trata el juego o app:** Es un duelo 3D multijugador LAN donde dos jugadores se enfrentan en un enfrentamiento cara a cara utilizando pistolas físicas conectadas vía Bluetooth.

**Definir las condiciones de victoria / derrota o finalización:** La victoria se logra al ser el jugador más rápido en disparar después de la señal. Si un jugador dispara antes de la señal, comete una falta (desenfunde fallido) y el oponente gana automáticamente. La ronda finaliza cuando un avatar ejecuta la animación de impacto/caída y se muestra la pantalla de victoria/derrota.

**Definir el loop general:** Inicia con los personajes espalda con espalda (Fase 1), caminan en direcciones opuestas (Fase 2), giran al recibir la señal "¡DISPARAN\!" (Fase 3), y finalmente ocurre el desenfunde y disparo (Fase 4), terminando con la visualización de resultados y un botón de revancha.

**Definir el "Upgrade":** Aunque el plan se centra en la lógica del duelo, el sistema permite la implementación de una interfaz de "Siguiente Ronda / Revancha" sincronizada, la cual funciona como mecanismo de continuidad tras finalizar el enfrentamiento.

**Definir la mecánica principal:** La mecánica es un duelo de reflejos: detección de pulsación física en la pistola (vía Bluetooth), procesamiento de latencia en red local (LAN), sincronización de animaciones 3D mediante *NetworkAnimator* y comparación de *timestamps* en el servidor para determinar quién fue más rápido.

**Definir qué recursos físicos son necesarios:**

* **Dos ordenadores (PC Host y PC Cliente).**  
* **Dos pistolas con microcontroladores (ESP32 o HC-05) y baterías LiPo.**  
* **Espacio físico suficiente para la conexión de red local y ubicación de los equipos.**  
* **Dispositivos de salida de audio (bocinas locales) para retroalimentación sonora.**  
* **Tomas de corriente para los equipos.**

**Definir si será multiplayer:** Sí, es multijugador a través de una red local (LAN).

**Definir si será competitivo:** Sí, es estrictamente competitivo, ya que el sistema compara marcas de tiempo para declarar a un único ganador por ronda.

**Definir qué lo hará divertido**: La inmersión de un duelo "cara a cara" con visuales 3D, el uso de hardware físico real (pistolas) con feedback háptico inmediato, y la tensión del temporizador aleatorio que desafía los reflejos del usuario.

**Definir si se vincula con proyectos de electrónica:** Sí, el proyecto está intrínsecamente vinculado a la electrónica mediante el uso de microcontroladores (ESP32/HC-05), circuitos *Debounce* para el gatillo y comunicación serial Bluetooth.

