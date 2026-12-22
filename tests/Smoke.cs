using System;
class Smoke {
 static int Main(){
    if(!CompactWizard.SelfTest())return 1;
    if(Scan.Role("--type=renderer",false)!="Interfaz / renderizado")return 2;
    if(Scan.Role("--type=utility --utility-sub-type=network.mojom.NetworkService",false)!="Servicio de red")return 3;
    if(Scan.Role("--fake--type=renderer",false)!="Función no identificada")return 4;
    if(Scan.Role(null,true)!="Proceso principal")return 5;
    Console.WriteLine("PASS: catalogo y clasificacion sintética.");return 0;
 }
}