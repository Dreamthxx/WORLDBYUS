"""Boxsand environmental foley. Python 3 + NumPy. No third-party recordings."""
from pathlib import Path
import wave
import sys

import numpy as np

RATE = 24000
OUT = Path(__file__).resolve().parents[2] / "Assets/Resources/BoxsandAudio/World"
LOOPS = dict(Fire=5.81, Current=4.17, Flow=5.47, Steam=3.83, Lava=5.23, Rain=5.01)
SHOTS = dict(Charge=.65, Flick=.24, Quench=.91, Splash=.81, Step=.38,
             Freeze=.89, Shatter=.72, Rubble=.93, Timber=.87, Corrode=.59,
             Raise=.75, Ignite=.46, Discharge=.44, Drain=.69)
TAU = np.pi*2


def make(name, duration, seed):
    rng = np.random.default_rng(seed)
    rand = rng.uniform
    loop = name in LOOPS
    overlap = int(.31*RATE) if loop else 0
    n = round(RATE*duration) + overlap
    t = np.arange(n)/RATE
    y = np.zeros(n)
    length = n/RATE

    def noise(count, lo, hi):
        f = np.fft.rfftfreq(count, 1/RATE)
        f[0] = .01
        spectrum = np.fft.rfft(rng.standard_normal(count))
        band = np.sqrt((1+(lo/f)**6)*(1+(f/hi)**6))
        out = np.fft.irfft(spectrum/band, n=count)
        return out / max(.0001, out.std())

    def wind(lo, hi, level, rate, amount=.73):
        grid = np.arange(0, length+1/rate, 1/rate)
        env = np.interp(t,grid,rand(1-amount,1+amount,len(grid)))
        y[:] += noise(n,lo,hi)*env*level

    def puff(at, lo, hi, amplitude, decay, attack=.0004, resonance=0, rise=0):
        start = int(at*RATE)
        size = min(n-start, int(decay*7*RATE))
        if size<12:
            return
        u = t[:size]
        env = -np.expm1(-u/attack)*np.exp(-u/decay)
        if resonance:
            x = np.sin(TAU*resonance*u*(1+rise*u/decay))
        else:
            x = noise(size,lo,hi)
        y[start:start+size] += x*amplitude*env

    def bubbles(at, span, count, level, base=430):
        # Short, rising liquid cavity modes. Smaller bubbles die out sooner.
        for _ in range(count):
            h = rand(0,1)
            f = base*rand(.58,1.28)*2**(h*2.8)
            d = rand(.006,.016)*(base/f)**.49
            puff(at+rand(0,span),0,0,level*rand(.28,1),d,.00035,f,rand(.018,.073))

    def snaps(at, span, count, level):
        for _ in range(count):
            time = at+rand(0,span)
            amp = level*rand(.23,1)
            puff(time,900,7800,amp,rand(.0008,.004),.00007)
            puff(time+.0008,120,720,amp*.65,.007)

    def spark(at, span, power):
        # Partial rectification and uneven gaps give the arc a ragged edge.
        for d in np.arange(0,span,.0083):
            if rand()<.27:
                continue
            amp = power*rand(.33,1.25)*(1-.65*d/span)
            puff(at+d,820,7200,amp,.0018,.00009)
            puff(at+d,180,1540,amp*.56,.0035)
            puff(at+d+.001,0,0,amp*.53,.004,.00005,rand(1470,2330),-.08)

    if name=='Fire':
        wind(74,260,.107,5)
        wind(220,680,.065,15)
        wind(1340,5400,.042,11)
        snaps(0,length,170,.22)
        for _ in range(27):
            at=rand(0,length)
            snaps(at,rand(.012,.105),rng.integers(2,6),rand(.4,1.05))
            puff(at,120,430,.28,.048,.008)
    elif name=='Current':
        drift=np.cumsum(noise(n,1,7))*.00042
        wavephase=TAU*124*t+drift
        buzz=np.tanh(2.5*np.sin(wavephase+.31*np.sin(wavephase*2.02)))
        y+=.056*buzz+.034*np.sin(2.03*wavephase)+.017*np.sin(5.09*wavephase)
        y+=noise(n,720,4840)*(.018+.078*np.maximum(0,buzz)**5)
        y*=.79+.19*np.sin(t*18)+.16*np.sin(t*49)
        for _ in range(28):
            spark(rand(0,length),rand(.016,.092),rand(.17,.63))
        bubbles(0,length,46,.076)
    elif name=='Flow':
        wind(123,580,.104,6)
        wind(710,3900,.097,17,.5)
        wind(2400,6800,.052,26)
        bubbles(0,length,1900,.22,326)
        bubbles(0,length,260,.32,654)
    elif name=='Steam':
        wind(2700,8800,.12,5,.37)
        wind(950,3400,.094,9)
        wind(400,1180,.033,16)
        snaps(0,length,95,.14)
    elif name=='Lava':
        wind(46,118,.20,3)
        wind(210,670,.05,7)
        for _ in range(35):
            at=rand(0,length)
            bubbles(at,.18,6,.57,96)
            puff(at,128,510,.17,.102,.009)
            snaps(at,.091,3,.19)
    elif name=='Rain':
        wind(620,5500,.064,4,.24)
        wind(1900,8500,.046,7,.24)
        for _ in range(1300):
            at=rand(0,length)
            puff(at,rand(430,1900),4300,rand(.04,.31),rand(.0012,.008))
        bubbles(0,length,220,.27,840)
    elif name in ('Charge','Flick','Discharge'):
        if name=='Charge':
            puff(.001,124,760,.59,.036)
            puff(.009,1150,4720,.29,.119,.007)
            spark(.001,.094,1.22)
            spark(.115,.09,.69)
            spark(.244,.064,.39)
            bubbles(.017,.29,64,.19,536)
        elif name=='Flick':
            spark(.001,.067,.92)
            spark(.086,.023,.53)
        else:
            spark(.001,.041,.31)
            bubbles(.012,.16,15,.21,410)
            puff(.002,240,1230,.21,.065)
    elif name=='Quench':
        puff(0,1310,7600,.55,.21,.023)
        puff(.006,260,1340,.35,.082,.004)
        snaps(.011,.19,26,.42)
        bubbles(.002,.32,58,.29)
    elif name in ('Splash','Step','Drain'):
        small = name=='Step'
        d=.042 if small else .12
        puff(.001,57,360,.58,d*.68,.002)
        puff(.007,250,1730,.36,d,.008)
        puff(.008,1670,5880,.27,d,.012)
        bubbles(.006,d*3,42 if small else 163,.58,266)
        bubbles(.03,d*4.1,21 if small else 68,.31,825)
        if name=='Drain':
            y[:]=y[::-1].copy()
            bubbles(.38,.22,38,.52,204)
    elif name in ('Freeze','Shatter'):
        freeze = name=='Freeze'
        puff(0,440,4470,.36,.088)
        if freeze:
            puff(.025,1740,6290,.17,.19,.083)
            for freq in [708,1109,1762]:
                puff(.03,0,0,.085,.15,.037,freq*rand(.95,1.04),.013)
        else:
            puff(0,84,410,.6,.075)
        for k in range(24 if freeze else 54):
            when=rand(0,.48 if freeze else .34)
            freq=rand(1120,4020)
            amp=rand(.15,.49)*(1-when)
            puff(when,1670,6950,amp,.003)
            puff(when,0,0,amp*.55,rand(.013,.065),.0002,freq)
            puff(when,0,0,amp*.23,.022,.0001,freq*1.68)
    elif name in ('Timber','Rubble','Raise'):
        wood=name=='Timber'
        puff(.012,60,290,.64,.138,.027)
        puff(.022,420,1930,.27,.14,.051)
        for k in range(21 if wood else 50):
            at=rand(.01,.55)
            f=rand(142,410) if wood else rand(110,755)
            level=rand(.25,.91)*(1-at)
            puff(at,f,6*f,level,.009)
            for ratio in [1,1.73,3.27]:
                puff(at,0,0,level*.57/ratio,.053 if wood else .026,.0002,f*ratio)
        if wood:
            for at in [.001,.065,.179]:
                snaps(at,.026,6,.53)
        if name=='Raise':
            y[:]=y[::-1].copy()
            puff(.55,65,340,1,.066)
    elif name=='Corrode':
        bubbles(0,.21,96,.58,665)
        puff(.015,2240,7000,.24,.143,.021)
    elif name=='Ignite':
        puff(.002,64,384,.64,.09,.012)
        puff(.019,300,2280,.35,.078,.008)
        snaps(.009,.28,23,.52)
    else:
        raise ValueError(name)
    dry=y.copy()
    for dt,gain in ((.017,.13),(.029,.087),(.046,.059),(.073,.036)):
        lag=int(RATE*dt)
        y[lag:]+=dry[:-lag]*gain
    if loop:
        # Overlap the start and end with equal-power ramps. Adjacent samples
        # at the wrap point come from the same uninterrupted source segment.
        angle=np.linspace(0,np.pi/2,overlap)
        y[:overlap]=y[:overlap]*np.sin(angle)+y[-overlap:]*np.cos(angle)
        y=y[:-overlap]
    else:
        y*=np.clip(t/.00065,0,1)*np.clip((t[-1]-t)/.047,0,1)**2
    y=np.tanh(y*(.175/y.std() if loop else 1.29/max(abs(y))))*.9
    return (y*32767).astype('<i2')


if __name__=='__main__':
    OUT.mkdir(parents=True,exist_ok=True)
    for i,(name,duration) in enumerate({**LOOPS,**SHOTS}.items()):
        if sys.argv[1:] and name not in sys.argv[1:]:
            continue
        for j in range(1 if name in LOOPS else 2):
            samples=make(name,duration,772+i*3+j)
            with wave.open(str(OUT/f'{name}{j}.wav'),'wb') as f:
                f.setparams((1,2,RATE,0,'NONE','not compressed'))
                f.writeframes(samples.tobytes())
