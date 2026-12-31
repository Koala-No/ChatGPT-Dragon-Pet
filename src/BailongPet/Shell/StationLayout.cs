namespace BailongPet;

internal sealed partial class StationWindow
{
    private bool arranged;
    private Label privacy = null!;
    private int Dip(int pixels) => (int)Math.Floor(pixels*96d/DeviceDpi+.01);

    private void Box(Control item,int x,int y,int w,int h)
    {
        int P(int n) => LogicalToDeviceUnits(n);
        item.Bounds=Rectangle.FromLTRB(P(x),P(y),P(x+w),P(y+h));
    }

    // Keep tabs outside the scrolling area. A 125% laptop can lose just
    // enough height to clip the primary action on an otherwise roomy screen.
    internal void FitDisplay(Rectangle work,bool center)
    {
        if (work.Width<=0 || work.Height<=0) throw new ArgumentOutOfRangeException(nameof(work));
        var desired=LogicalToDeviceUnits(new Size(980,650)) + (Size-ClientSize);
        int width=Math.Min(desired.Width,work.Width), height=Math.Min(desired.Height,work.Height);
        int x=center ? work.Left+(work.Width-width)/2 : Math.Clamp(Left,work.Left,work.Right-width);
        int y=center ? work.Top+(work.Height-height)/2 : Math.Clamp(Top,work.Top,work.Bottom-height);
        Bounds=new Rectangle(x,y,width,height);
        int w=Dip(ClientSize.Width);
        bool stacked=w<756;
        bool shortScreen=Dip(ClientSize.Height)<640;
        bool ribbon=stacked && w>=492 && Dip(ClientSize.Height)<480;
        int top=ribbon ? 54 : stacked ? 102 : shortScreen ? 58 : 68;
        header.SuspendLayout();
        header.Height=LogicalToDeviceUnits(top);
        int margin=w>=950 ? 22 : 12;
        int mid=stacked ? 26 : top/2-2;
        bool compact=ribbon || w<435;
        Box(mark,margin,mid-20,48,40);
        nameplate.Visible=!ribbon && w>=355;
        Box(nameplate,margin+55,mid-21,112,42);
        Box(gear,w-margin-45,mid-18,41,37);
        Box(effects,w-margin-94,mid-18,41,37);
        int frameWidth=compact ? 41 : 123;
        Box(frame,w-margin-105-frameWidth,mid-18,frameWidth,37);
        UpdateFrameButton();
        int gap=stacked ? 4 : 8;
        int across=ribbon ? Math.Min(440,w-2*margin-212) :
            stacked ? w-2*margin : Math.Min(440,w-2*margin-417);
        int start=ribbon ? (w-across)/2-50 :
            stacked ? margin : Math.Min((w-across)/2-4,w-margin-105-frameWidth-across-10);
        int button=(across-(tabs.Count-1)*gap)/tabs.Count;
        for (int i=0;i<tabs.Count;i++)
            Box(tabs[i],start+i*(button+gap),stacked && !ribbon ? 48 : mid-22,button,46);
        header.ResumeLayout(true);
        PerformLayout();
        arranged=true;
        ArrangeContent();
    }

    private void ArrangeContent()
    {
        content.SuspendLayout();
        content.AutoScrollPosition=Point.Empty;
        content.AutoScrollMinSize=Size.Empty;
        int available=Dip(content.Height);
        bool stacked=Dip(content.Width)<756;
        int minimum=current switch
        {
            StationPage.Focus => 346,
            StationPage.Inbox or StationPage.Replies when stacked => 441,
            _ => TightPhotoHeight
        };
        bool fullColumn=stacked && current==StationPage.Photo;
        int h=fullColumn ? PageHeight : Math.Clamp(available-8,minimum,PageHeight);
        int scrollWidth=stacked || available<h+8
            ? SystemInformation.GetVerticalScrollBarWidthForDpi(DeviceDpi) : 0;
        int w=Dip(content.Width-scrollWidth);
        int gutter=w>=950 ? 24 : w>=500 ? 16 : 6;
        int space=w>=950 ? 26 : 16;
        int right=stacked ? Math.Max(0,(w-PageWidth)/2) : w-PageWidth-gutter;
        int width=stacked ? Math.Min(600,Math.Max(PageWidth,w-2*gutter)) : right-space-gutter;
        int left=stacked ? (w-width)/2 : gutter;
        int thumb=width>=560 && h>540 ? 85 : width>=445 ? 73 : 62;
        int gap=h>540 ? 12 : 7;
        int size=stacked ? width : Math.Min(width,(h+3-thumb-gap)*200/155);
        // Keep a whole postcard and its four destinations in view on short displays.
        bool portraitColumn=stacked && current is StationPage.Photo or StationPage.Replies;
        bool side=current!=StationPage.Inbox && width>=368 && available>=198 &&
            available<(size*155+100)/200+gap+thumb;
        if (side) size=Math.Min(width*3/4,(available-6)*200/155);
        // On a narrow portrait display, leave the four names and guest toggles visible.
        if (portraitColumn && !side && width<414 && (size*155+100)/200+gap+thumb+145>available)
        {
            gap=7;
            thumb=50;
            int budget=available-gap-thumb-145-3;
            size=Math.Min(width,Math.Max(PageWidth,budget*200/155));
        }
        int picture=(size*155+100)/200;
        int group=side ? picture : picture+gap+thumb;
        int rail=side ? Math.Min(width-size,186) : 0;
        int offset=(width-size-rail)/2;
        int y=stacked || side ? 0 : Math.Max(0,(Math.Min(h,available)-group)/2);
        bool focusFirst=stacked && current==StationPage.Focus;
        if (focusFirst) y=h+15;
        Box(canvas,left+offset,y,size,picture);
        letterCanvas.Bounds=canvas.Bounds;
        for (int i=0;i<places.Count;i++)
        {
            if (side)
            {
                int top=picture*i/4, bottom=picture*(i+1)/4;
                Box(places[i],left+offset+size+7,y+top,rail-7,bottom-top);
                continue;
            }
            int x=(size+12)*i/4;
            int end=(size+12)*(i+1)/4;
            Box(places[i],left+offset+x-3,y+picture+gap,end-x-6,thumb);
        }
        int first=current==StationPage.Inbox ? h : group;
        int tools=stacked && !focusFirst ? first+15 : 0;
        int toolHeight=current==StationPage.Focus ? Math.Max(h,TightPhotoHeight) : h;
        var focusPanel=panels[(int)StationPage.Focus];
        focusPanel.TabIndex=focusFirst ? 0 : places.Count+1+(int)StationPage.Focus;
        foreach (var panel in panels)
        {
            int height=panel==focusPanel ? h : toolHeight;
            panel.Bounds=new Rectangle(LogicalToDeviceUnits(right),LogicalToDeviceUnits(tools),
                LogicalToDeviceUnits(PageWidth),LogicalToDeviceUnits(height));
        }
        int footer=toolHeight-50;
        Box(print,0,footer,132,50);
        Box(motionPrint,139,footer,80,50);
        Box(cleanShot,226,footer,80,50);
        int note=ArrangePhotoRows(toolHeight);
        Box(feedback,0,note,306,Math.Min(56,footer-note));
        HistoryButtons();
        ArrangeFocusTools(h,available);
        ArrangeReplies(toolHeight);
        ArrangeMail(left,width,toolHeight);
        // Keep the last section whole when it just fits below the fixed header.
        int last=focusFirst ? group : h;
        int pad=available>=last ? Math.Min(14,(available-last)/2) : 14;
        int depth=stacked ? first+15+h+pad : Math.Max(h,first)+5;
        content.AutoScrollMinSize=new Size(0,LogicalToDeviceUnits(depth));
        content.ResumeLayout(true);
    }

    private void ArrangeMail(int x,int width,int height)
    {
        bool compact=height<505;
        int privacyTop=compact ? 376 : 452;
        runTitle.Top=LogicalToDeviceUnits(compact ? 224 : 263);
        runHint.Top=LogicalToDeviceUnits(compact ? 258 : 305);
        runHint.Height=LogicalToDeviceUnits(compact ? 60 : 78);
        copyCommand.Top=LogicalToDeviceUnits(compact ? 326 : 398);
        Box(privacy,0,privacyTop,306,height-privacyTop);
        int pad=width>=450 ? 19 : 8;
        Box(mailbox,x,0,width,height);
        int keyTop=compact ? 6 : 14;
        Box(inboxTitle,pad+3,keyTop-4,Math.Min(165-pad,width-145),43);
        Box(clear,width-pad-128,keyTop,128,35);
        int room=Math.Min(152,width-2*pad-290);
        if (room>=112) Box(unread,169,keyTop,room,35);
        else Box(unread,pad,keyTop-3,Math.Min(width-145,151),41);
        int first=compact ? 52 : 69;
        int pitch=(height-(compact ? 101 : 127))/PerPage;
        for (int i=0;i<rows.Count;i++)
        {
            var row=rows[i];
            Box(row,pad,first+i*pitch,width-2*pad,pitch-2);
            row.Arrange(width-2*pad,pitch-2);
        }
        int available=Dip(content.Height);
        if (compact && available<365)
        {
            int center=(Math.Max(176,available)+48)/2;
            int side=(width-292)/2;
            Box(empty,side,center-47,115,94);
            Box(noMail,side+115,center-43,177,36);
            Box(example,side+131,center+2,144,42);
        }
        else
        {
            int center=height/2;
            Box(empty,(width-192)/2,center-141,192,155);
            Box(noMail,pad,center+26,width-2*pad,36);
            Box(example,(width-144)/2,center+83,144,42);
        }
        int bottom=height-(compact ? 44 : 48);
        Box(previous,width-pad-148,bottom+1,36,36);
        Box(pageNumber,width-pad-110,bottom+1,68,36);
        Box(next,width-pad-40,bottom+1,36,36);
        LayoutMailLabels();
    }

    private void LayoutMailLabels()
    {
        bool little=Dip(mailbox.Width)<440;
        inboxTitle.Visible=inbox.Unread==0 || unread.Left>=inboxTitle.Right;
        if (little && inbox.Letters.Count>0 && next.Visible)
            info.Text=$"共 {inbox.Letters.Count} 封";
        int width=Dip(mailbox.Width);
        int pad=width>=450 ? 19 : 8;
        int height=Dip(mailbox.Height);
        Box(info,pad,height-(mailbox.Height<LogicalToDeviceUnits(505) ? 44 : 48),width-2*pad-(next.Visible ? 157 : 0),39);
    }
}
