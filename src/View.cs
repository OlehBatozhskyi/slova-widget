using System;

class View
{
    public Mon M;
    public Layered Bar = new Layered(),
        Tip = new Layered(),
        Sen = new Layered();
    public string SenSig = "";
    public bool SenHover;
    public int SenW,
        SenTicks;
    public double SenOff;
    public Layered SenTip = new Layered();
    public TipFx SenFx;
    public string MidKey = "";
    public int Dir;
    public bool Drag;
    public int DragX;
    public TipFx Fx;
    public string Pos = "R";
    public string Sig = "",
        Key = "",
        GapKey = "";
    public int Fade = 255;
    public double Off = new Random().NextDouble();
    public int Dy,
        Mid;
}
