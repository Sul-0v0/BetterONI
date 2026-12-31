using TMPro;
using UnityEngine;

namespace OxygenOptional {
    internal sealed partial class QualityGuide {
        // Keep photographs when the scene is language-neutral. Crop name tags
        // in UV space, including on zoom. For text-heavy captures, render the
        // corresponding example with native icons instead of decoding a bitmap.
        bool Illustrated(Transform box,string key,int w,int h,out Rect? region) {
            region=null;
            switch(key) {
                case "Copy": case "EngineIcons": case "BlockedLaunch": case "FallingBefore":
                case "FallingAfter": case "WeakWire": case "WeakBridge": case "HighGas":
                case "NaturalSeeds": case "NaturalVine": return false;
                case "Idle": region=new Rect(0,.16f,1,.84f);return false;
                case "PillAnimation": region=new Rect(0,.20f,1,.80f);return false;
                case "GasPorts": case "LiquidPorts": region=new Rect(0,0,1,.44f);return false;
                case "BulkHideIcons": region=new Rect(0,0,.72f,1);return false;
                case "Drag": DragSketch(box);return true;
                case "Text":
                    Controls.Box(box,key,0,0,w,h,Controls.Inset);
                    Caption(box,"Tallow Gear Balm × 2   (160 kg total, 80 kg each)",8,0,w-16,h,18,Controls.Title,false,Center);
                    return true;
                case "GasKey":
                    Controls.Box(box,key,0,0,w,h,Controls.Inset);
                    QualityIcons.Tile(box,"HighGasOverlay",7,6,40);
                    Caption(box,"High Pressure",54,0,151,h,16,Controls.Label,true);
                    Caption(box,"On",209,0,52,h,16,Controls.Success,true,Center);
                    return true;
                case "Species": case "Counts": SensorSketch(box,key=="Counts");return true;
            }
            string icon,title,subject,result;
            switch(key) {
                case "Facade": icon="ExteriorWall";title="Drywall";subject="Select a blueprint";result="Set as Default";break;
                case "Material": icon="Ladder";title="Ladder";subject="Choose Sandstone";result="Set Default Material";break;
                case "Favorites": icon="Tile";title="Base";subject="Select Tile";result="Add to Favorites";break;
                case "Locator": icon="WireLocator";title="Wire";subject="Max wattage   1 kW";result="Locate Weakest Wire";break;
                case "CoolSteel": case "HotSteel":
                    icon="RefineryForecast";title="Steel   100 kg";subject=key=="CoolSteel"?"Water   20 °C":"Water   80 °C";
                    result=key=="CoolSteel"?"Output   76 °C":"Output   136 °C";break;
                case "StationChip": case "StationFarm":
                    bool chip=key=="StationChip";
                    icon=chip?"PowerStationTools":"FarmStationTools";title=chip?"Power Control Station":"Farm Station";
                    subject=chip?"Microchip recipe":"Micronutrient Fertilizer recipe";result="1 unit per order";break;
                case "RailGun": icon="RailGunReturn";title="Interplanetary Launcher";subject="Review cargo";result="Return Materials";break;
                case "Cargo": icon="CargoReasons";title="Rocket Platform";subject="Unloader offline";result="Water blocked by filter";break;
                case "BuildPinyin": icon="BatterySmart";title="Power";subject="zndc";result="Smart Battery";break;
                case "BuildAlias": icon="GlassTile";title="Base";subject="bolizhuan";result="Window Tile";break;
                case "Hunger": icon="CritterHunger";title="Hatch";subject="Starving";result="Status only";break;
                case "Notify": icon="ParticleInjury";title="Radbolt injury";subject="Otto was hit";result="Click to locate Otto";break;
                case "Space": icon="RenameWorld";title="Rename Asteroid";subject="Metal Base";result="Confirm";break;
                case "Bed": icon="ReturnBed";title="Cot";subject="Available on landing";result="Reassigned to Ellie";break;
                case "Return": icon="UnloadArtifacts";title="Unload Artifacts";subject="2 artifacts selected";result="Confirm unloading";break;
                case "EmptyBottles": icon="EmptyBottles";title="Empty Water bottles";subject="2 bottles selected, 20 kg total";result="Confirm orders";break;
                case "NaturalMenu": icon="NaturalSeeds";title="Food";subject="Wild Plant";result="Choose a seed";break;
                case "NeuralChoice": icon="NeuralVacillator";title="Choose a trait";subject="Select Regenerative";result="Apply trait";break;
                case "NeuralResult": icon="NeuralVacillator";title="Result";subject="Ruby";result="Gained Regenerative";break;
                case "AutoCompost": icon="AutoCompost";title="Compost";subject="Auto-collect";result="Selected   Balm Lily Flower";break;
                case "RoomReasons": icon="RoomReasons";title="Nature Reserve";subject="Park Sign present";result="Missing 4 wild plants";break;
                default:return false;
            }
            int size=Mathf.Min(86,h-110,w/2),top=(h-size-108)/2;
            Controls.Box(box,"Example",0,0,w,h,Controls.Inset);
            Caption(box,title,6,top,w-12,31,17,Controls.Title,true,Center);
            QualityIcons.Tile(box,icon,(w-size)/2,top+37,size);
            Caption(box,subject,6,top+size+41,w-12,28,16,Controls.Light,false,Center);
            Controls.Box(box,"Result",10,top+size+76,w-20,32,Controls.Card);
            bool warning=key=="HotSteel" || key=="Cargo" || key=="RoomReasons";
            Caption(box,result,14,top+size+76,w-28,32,16,warning?Controls.Tip:Controls.Success,true,Center);
            return true;
        }
        void SensorSketch(Transform box,bool eggs) {
            Controls.Box(box,"Filters",0,0,271,455,Controls.Inset);
            Controls.Box(box,"FilterTitle",0,0,271,44,Controls.Heading);
            Caption(box,"Critter Sensor",12,0,245,44,17,Controls.Title,true);
            Caption(box,"Hatch",12,57,247,35,17,Controls.Label,true,Center);
            string[] names={"Adult","Hatchling","Egg"};
            string[] icons={"Hatch","HatchBaby","HatchEgg"};
            for(int i=0;i<3;i++) {
                int y=105+74*i;
                bool selected=i==(eggs?2:0);
                Controls.Box(box,"Species",10,y,251,66,selected?Controls.Mint:Controls.Card);
                QualityIcons.Tile(box,icons[i],17,y+7,52);
                Caption(box,names[i],78,y,104,66,16,Controls.Label,true);
                Caption(box,selected?"On":"Off",194,y,52,66,16,Controls.Title,true,Center);
            }
            Caption(box,"Current count",11,340,249,33,16,Controls.Light,false,Center);
            Caption(box,eggs?"1":"2",11,375,249,54,27,Controls.Success,true,Center);
        }
        void DragSketch(Transform box) {
            Controls.Box(box,"Area",0,0,618,268,Controls.Inset);
            const int x=37,y=16,d=34;
            var edge=Controls.RGB(253,186,90);
            Controls.Box(box,"Frame",x-2,y-2,16*d+4,6*d+4,edge);
            Controls.Box(box,"Selection",x,y,16*d,6*d,Controls.RGB(82,69,52));
            for(int i=1;i<16;i++)Controls.Line(box,x+i*d,y+3*d,1,6*d,0,Controls.Divider);
            for(int i=1;i<6;i++)Controls.Line(box,x+8*d,y+i*d,16*d,1,0,Controls.Divider);
            QualityIcons.Place(box,"PlanterBox",x+d,y+5*d,d);
            QualityIcons.Place(box,"Ladder",x+11*d,y+5*d,d);
            Controls.Box(box,"Door",x+13*d,y+4*d,d,2*d,Controls.Tile);
            QualityIcons.Place(box,"ManualPressureDoor",x+12*d,y+4*d-d/2,3*d);
            QualityIcons.Tile(box,"MeshTile",x+5*d,y+5*d,d);
            QualityIcons.Tile(box,"Tile",x+4*d,y+4*d,d);
            Controls.Box(box,"Dimensions",x+5*d,y+2*d,6*d,2*d,Controls.Inset);
            Caption(box,"16 × 6",x+5*d,y+2*d,6*d,d,19,edge,true,Center);
            Caption(box,"96 tiles",x+5*d,y+3*d,6*d,d,16,edge,false,Center);
            Caption(box,"Usable room area   92 tiles",0,227,618,32,16,DragAssist.AreaGreen,true,Center);
        }
    }
}
