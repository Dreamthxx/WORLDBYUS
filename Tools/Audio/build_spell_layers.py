"""Offline 24 kHz spell textures. Rebuild with Python 3 + NumPy."""
from pathlib import Path
import wave
import numpy as np

OUT = Path(__file__).resolve().parents[2] / 'Assets/Resources/BoxsandAudio/Spells'
RATE = 24000
ASPECTS = ['Arcane', 'Fire', 'Frost', 'Storm', 'Void', 'Sun', 'Wind', 'Water']
FORMS = dict(Bolt=.29, Beam=.54, Open=.76, Close=.47, Suction=.24, Land=.39,
             Mass=.75, Wake=.56, Cut=.21, Rebound=.33, Hold=.42, Release=.32,
             Burst=1.14, Wood=.37, Metal=.41, Dust=.29, Rock=.49)


def render(name, duration, seed, loop=False):
    rng = np.random.default_rng(seed)
    rand = rng.uniform
    overlap = int(.24*RATE) if loop else 0
    n = round(duration*RATE)+overlap
    t = np.arange(n)/RATE
    y = np.zeros(n)
    f = np.fft.rfftfreq(n, 1/RATE)
    f[0] = .001
    tau = 2*np.pi

    def noise(lo, hi):
        spec = np.fft.rfft(rng.standard_normal(n))
        s = np.fft.irfft(spec/np.sqrt((1+(lo/f)**8)*(1+(f/hi)**8)), n=n)
        return s/s.std()

    def gust(lo, hi, level, peak, tail, ripple=10):
        grid = np.arange(0, t[-1]+1/ripple, 1/ripple)
        env = np.interp(t, grid, rand(.55, 1.4, len(grid)))
        if not loop:
            env *= np.exp(-np.abs((t-peak)/np.where(t<peak, peak*.58, tail))**1.35)
        y[:] += level*env*noise(lo, hi)

    def mode(at, hz, amp, life, fall=0, attack=.0008, rough=0):
        start = int(at*RATE)
        size = min(n-start, int(life*RATE*7))
        if size < 4:
            return
        u = t[:size]
        phase = tau*(hz*u+fall*life*(1-np.exp(-u/life)))
        env = -np.expm1(-u/attack)*np.exp(-u/life)
        y[start:start+size] += amp*env*(np.sin(phase)+rough*rng.standard_normal(size))

    def grains(count, lo, hi, amp, life, rough, fall=0):
        for _ in range(int(count*t[-1] if loop else count)):
            at = rand(0,t[-1]) if loop else rand(0,t[-1]*.8)**1.5
            pitch = rand(lo, hi)
            mode(at, pitch, rand(.2,1)*amp*(1 if loop else np.exp(-at*5)),
                 rand(.42,1.5)*life, pitch*fall, .00016, rough)

    def body(hz, strength, decay):
        mode(.002,hz,strength,decay,hz*1.2,.003)
        gust(54,182,strength*.45,.025,decay)

    if name == 'Fire':
        gust(63,200,.77,.103,.201,12)
        gust(220,675,.47,.158,.142,26)
        gust(1720,4800,.12,.078,.18,27)
        grains(67,310,1800,1.51,.003,.93,.4)
        grains(23,120,440,1.11,.015,.35)
        if not loop:
            y *= -np.expm1(-t/.046)
            gust(120,350,.47,.049,.091,18)
    elif name == 'Frost':
        gust(1240,5400,.17,.012,.12,19)
        grains(42,1900,5300,.82,.012,.18)
        for i in range(15 if loop else 6):
            at = rand(0,t[-1]) if loop else .006+i**1.65*.012
            h = rand(520,1230)
            for partial in (1,2.43,3.88):
                mode(at,h*partial,1.1/partial,.061/partial,0,.00025,.18)
    elif name == 'Storm':
        phase = tau*119*t+.18*noise(14,49)
        arc = np.maximum(0,np.sin(phase))**5
        y += (.46*np.tanh(np.sin(phase)*6)+arc*noise(900,5200)*.97)
        y += .19*np.sin(phase*4.04+.41*noise(31,230))
        grains(31,810,2200,1.53,.0026,.64,.85)
        if loop:
            y *= .68+.29*noise(2,20)
        else:
            # Intermittent conduction in three closely spaced arc strikes.
            shape = np.zeros(n)
            for at,life,amp in ((0,.060,1),(.095,.036,.83),(.173,.076,.66),(.308,.045,.23)):
                shape += amp*(t>=at)*np.exp(-(t-at)/life)
            y *= shape
            gust(1470,4350,.34,.008,.015,31)
    elif name == 'Void':
        gust(39,84,.7,.153,.2,8)
        gust(110,173,.3,.138,.103)
        gust(280,400,.19,.091,.036)
        if not loop:
            mode(.135,49,1.5,.17,53,.022)
            y *= np.clip((.51-t)/.23,0,1)
    elif name == 'Sun':
        gust(550,2200,.17,.054,.22)
        for h in (327,330,653,981,1647,2597):
            s = np.sin(tau*h*t+.28*noise(2,11))*(327/h)**.65
            y += s*(.68+.22*noise(2,9) if loop else -np.expm1(-t/.024)*np.exp(-t/.22))
        grains(12,1540,5100,.28,.026,.15)
    elif name == 'Arcane':
        for h in (142,218,397):
            gust(h*.97,h*1.04,.6,.065,.172)
        gust(460,840,.28,.021,.094)
        grains(15,110,320,.66,.04,.15)
    elif name == 'Wind':
        for lo,hi,peak in [(1200,3800,.018),(460,1140,.08),(150,420,.17)]:
            gust(lo,hi,.54,peak,.115,8)
    elif name == 'Water':
        gust(88,520,.71,.042,.139,19)
        gust(580,4600,.28,.086,.104,29)
        grains(159,340,2060,1.51,.012,.08,-.23)
        grains(42,170,590,1.27,.022,.06,-.31)
    elif name == 'Bolt':
        gust(145,730,1,.016,.054)
        gust(900,2700,.47,.006,.063)
        body(108,1.4,.046)
    elif name == 'Beam':
        gust(1800,5100,.79,.008,.061)
        gust(620,1440,.58,.044,.162)
        gust(320,450,.59,.11,.13)
        grains(23,920,3200,.74,.004,.5)
    elif name in ('Open','Close'):
        gust(54,190,.57,.19,.25)
        gust(331,660,.45,.25,.135)
        gust(990,1900,.24,.32,.12)
        if name == 'Close':
            y = y[::-1].copy()
    elif name in ('Suction','Release'):
        gust(100,410,.84,.166,.025)
        gust(510,3300,.52,.117,.048)
        if name=='Release':
            y = y[::-1].copy()
    elif name in ('Mass','Land','Burst'):
        body(dict(Mass=63,Land=89,Burst=51)[name],2,.092 if name=='Land' else .171)
        if name == 'Burst':
            gust(45,170,1.21,.081,.371)
            gust(130,480,.88,.043,.239)
            gust(440,2800,.53,.018,.157)
            grains(51,160,790,1.26,.015,.59)
        if name == 'Land':
            grains(25,140,720,.86,.012,.69)
    elif name == 'Wake':
        gust(90,390,.7,.069,.21)
        gust(680,2700,.23,.101,.121)
    elif name == 'Cut':
        gust(2100,6700,.69,.016,.023)
        gust(370,1200,.65,.036,.051)
        grains(11,1510,2610,1.21,.006,.31)
    elif name == 'Rebound':
        for h in (470,1388,2131):
            mode(0,h,.94,.048,h*.3,.00024,.31)
        gust(1400,3100,.56,.021,.051)
    elif name=='Hold':
        gust(177,660,.65,.041,.137)
        grains(25,620,2940,1,.014,.24)
        y = np.interp((1-np.exp(-t*9))*.149,t,y)*np.exp(-t*8)
    elif name=='Rock':
        for h in (96,155,288,443):
            mode(0,h,.71,.046,0,.0008,.08)
        gust(234,1500,.74,.007,.036)
        grains(39,372,1840,.87,.009,.52)
    else:
        wood = name=='Wood'
        metal = name=='Metal'
        gust(115,880,.43,.006,.052)
        grains(24,184,1140,.79,.013,.49)
        if metal or wood:
            for h in ([323,818,1523,2406] if metal else [168,272,470]):
                mode(0,h,1,.107 if metal else .039,0,.00019,.09)

    dry = y.copy()
    for dt,gain in ((.017,.13),(.029,.087),(.046,.059),(.073,.036),(.112,.047),(.142,.031),(.197,.029),(.228,.018)):
        lag = round(RATE*dt)
        if lag < n:
            y[lag:] += gain*dry[:-lag]
    if loop:
        a = np.linspace(0,np.pi/2,overlap)
        y[:overlap] = y[:overlap]*np.sin(a)+y[-overlap:]*np.cos(a)
        y = y[:-overlap]
        gain = .162/y.std()
    else:
        y *= np.clip(t/.0007,0,1)*np.clip((t[-1]-t)/.059,0,1)**2
        gain = min(2.5/abs(y).max(),.196/y[:int(.185*RATE)].std())
    return (np.tanh(y*gain)*29200).astype('<i2')


if __name__ == '__main__':
    OUT.mkdir(exist_ok=True, parents=True)
    for i,(name,seconds) in enumerate(list(dict.fromkeys(ASPECTS,.69).items())+list(FORMS.items())):
        for loop in range(2 if name in ASPECTS else 1):
            pcm = render(name, 2.31+i*.061 if loop else seconds, 4325+i*2+loop, loop)
            with wave.open(str(OUT/(name+('Loop' if loop else '')+'.wav')),'wb') as file:
                file.setparams((1,2,RATE,0,'NONE','not compressed'))
                file.writeframes(pcm.tobytes())
