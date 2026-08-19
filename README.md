# SysPulse (مدیریت سیستم) 🚀

<div align="center">

![SysPulse Architecture](https://img.shields.io/badge/Platform-Windows%2010%20%7C%2011-blue?style=for-the-badge&logo=windows)
![.NET 9](https://img.shields.io/badge/.NET-9.0-512BD4?style=for-the-badge&logo=dotnet)
![Architecture](https://img.shields.io/badge/Architecture-x64-black?style=for-the-badge)
![Status](https://img.shields.io/badge/Status-Active-brightgreen?style=for-the-badge)

**Next-Generation Windows System Monitor & Process Optimization Dashboard**  
*Ultra-fast, Zero-Bloat, Native Win32 GDI/DIB Layered Rendering with Pure .NET 9 BCL.*

[ویژگی‌ها](#-ویژگیهای-کلیدی) • [Features](#-key-features) • [ساخت و اجرا](#-نحوه-ساخت-و-اجرا-build--run) • [طراحی و معماری](#-معماری-فنی-architecture)

</div>

---

## 🌟 ویژگی‌های کلیدی (Key Features)

- **رابط کاربری مدرن ۳ ستونه (3-Column Obsidian Glass UI):**
  - **سایدبار ناوبری هوشمند:** دسترسی سریع به برنامه‌های فعال، پردازه‌ها، عملکرد سیستم، راهکارهای هوشمند و تنظیمات.
  - **پنل مرکزی مدیریت برنامه‌ها:** نمایش برنامه‌های در حال اجرا با آیکون واقعی استخراج‌شده از فایل‌های اجرایی (`IconCache`)، دسته‌بندی موضوعی، درصد CPU، مصرف دقیق رم و نرخ خواندن/نوشتن دیسک و شبکه.
  - **پنل تله‌متری و سلامت سیستم:** گیج‌های دایره‌ای نئونی (Radial Gauges) برای CPU، RAM، GPU و دیسک، همراه با نمودار زنده و هموار ۴ کاناله منابع و پیشنهاد هوشمند بهینه‌سازی (Smart Advisor).
- **عملکرد فوق‌العاده سریع و سبک:**
  - رندرینگ مستقیم با Win32 GDI و DIB Section بدون نیاز به کتابخانه‌های سنگین WPF یا WinUI.
  - مصرف رم زیر ۵۰ مگابایت و نرخ فریم پایدار ۶۰ FPS.
- **تله‌متری و اندازه‌گیری دقیق و واقعی:**
  - اندازه‌گیری واقعی مصرف CPU بر مبنای QPC و واحدهای ۱۰۰ نانوثانیه با تفکیک System Idle Process.
  - مرتب‌سازی تعاملی جدول، انتخاب دسته‌جمعی پروسه‌ها و قابلیت بستن ایمن برنامه‌ها با اعمال Focus Policy.

---

## 🛠 نحوه ساخت و اجرا (Build & Run)

### پیش‌نیازها
- Windows 10 (نسخه 1903 یا جدیدتر) یا Windows 11
- .NET 9.0 SDK

### دستور ساخت و انتشار نسخه تک‌فایلی (Single-File Publish)
```powershell
# بازیابی و انتشار نسخه بهینه‌شده x64
dotnet publish src/SysPulse.App/SysPulse.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:PublishTrimmed=true -p:TrimMode=partial -o dist/x64

# کپی فایل نهایی
Copy-Item dist/x64/SysPulse.App.exe dist/SysPulse-x64.exe
```

### اجرای تست‌های خودکار
```powershell
dotnet test tests/SysPulse.Core.Tests/SysPulse.Core.Tests.csproj -c Release
```

---

## 📐 معماری فنی (Architecture)

```
SysPulse/
├── src/
│   ├── SysPulse.App/        # برنامه اصلی Win32 Native و داشبورد گرافیکی
│   │   ├── Features/        # دستیار هوشمند بهینه‌سازی منابع (SmartAdvisor)
│   │   ├── Metrics/         # خواندن تله‌متری پردازنده‌ها و پردازه‌ها (ProcessReader)
│   │   ├── Native/          # ارتباط مستقیم با P/Invokeهای Win32 و GDI32
│   │   ├── Render/          # موتور گرافیکی DrawKit، کش فونت و استخراج آیکون (IconCache)
│   │   ├── Settings/        # مدیریت تنظیمات و ذخیره‌سازی کانفیگ
│   │   └── Ui/              # پنجره‌ها و کامپوننت‌های بصری (DashboardWindow, ProcessListView)
│   └── SysPulse.Core/       # کتابخانه خالص منطق پایه، فرمت‌کننده‌ها و زبان (I18n)
└── tests/
    └── SysPulse.Core.Tests/ # تست‌های واحد (Unit Tests) با پوشش کامل
```

---

<div align="center">
  <sub>SysPulse © 2026 - کنترل بیشتر، عملکرد بهتر</sub>
</div>
