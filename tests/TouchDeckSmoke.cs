using System;
using System.Drawing;

partial class Orbit {
    static void CheckDeckTouchProtection(){
        Require(TouchModeEligible(true,true,true,false,true,false,true),"Secondary Deck protection not enabled");
        Require(!TouchModeEligible(true,true,true,false,true,false,false),"Primary display must not intercept touch");
        Require(!TouchModeEligible(true,true,true,true,true,false,true),"Editing must use normal Windows interaction");
        Require(!TouchModeEligible(true,true,false,false,true,false,true),"Dashboard must remain unchanged");
        Require(!TouchModeEligible(true,true,true,false,false,false,true),"Hidden Deck must not sample the cursor");
        Require(!TouchModeEligible(true,true,true,false,true,true,true),"Dialogs must keep normal touch behavior");
        Require(!TouchModeEligible(false,true,true,false,true,false,true),"Opt-out must stop protection");
        Require(TouchPromotedMouse(unchecked((long)0xff515780U)),"Windows touch origin not recognized");
        Require(!TouchPromotedMouse(unchecked((long)0xff515701U))&&!TouchPromotedMouse(0),"Pen or real mouse was treated as touch");
        long coords=(unchecked((ushort)-1300))|((long)unchecked((ushort)-42)<<16);
        Require(PointerScreenPoint(coords)==new Point(-1300,-42),"Signed virtual-screen coordinates were lost");
        var panel=new Rectangle(1920,0,2560,720);
        var mouse=new Point(-200,220);var tap=new Point(2200,190);var active=(IntPtr)17;
        Point restored;
        var guard=new TouchCursorState();
        guard.Observe(mouse,true,100,panel);
        guard.Begin(tap,false,125,panel,active);
        Require(guard.Finish(tap,tap,active,out restored)&&restored==mouse,"Displaced cursor did not restore to its recent primary position");
        Require(!guard.Finish(tap,tap,active,out restored),"A second restore was attempted for the same tap");
        guard.Begin(tap,false,700,panel,active);
        Require(!guard.Finish(tap,tap,active,out restored),"Stale primary cursor was restored");
        guard.Observe(mouse,true,900,panel);
        guard.Begin(mouse,true,910,panel,active);
        Require(!guard.Finish(mouse,tap,active,out restored),"Undisplaced cursor was warped");
        guard.Begin(mouse,true,920,panel,active);
        Require(!guard.Finish(tap,tap,(IntPtr)28,out restored),"Foreground change was overridden");
        guard.Begin(mouse,true,930,panel,active);
        guard.Observe(new Point(-100,220),true,935,panel);
        Require(!guard.Finish(tap,tap,active,out restored),"Real mouse movement during touch was ignored");
        guard.Observe(tap,true,940,panel);
        guard.Begin(tap,true,950,panel,active);
        Require(!guard.Finish(tap,tap,active,out restored),"Mouse that was already on the Deck was warped");
        guard.Begin(mouse,true,960,panel,active);
        Require(!guard.Finish(new Point(2400,300),tap,active,out restored),"Unrelated position on second display was warped");
        Console.WriteLine("Deck touch protection policy, touch source, virtual coordinates and cursor restoration passed");
    }
}
