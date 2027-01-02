// A pretended DualShock 4, and a pretended game that reads what NyaPad makes of it
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <unistd.h>
#include <fcntl.h>
#include <poll.h>
#include <sys/wait.h>
#include <errno.h>
#include <signal.h>
#include <pthread.h>
#include <sys/ioctl.h>
#include <linux/uinput.h>
static int fake; static volatile int strong=-1, weak=-1, playing=-1; static int bad=0;
#define OK(c,t) do{int r=(c);printf("%s  %s\n",r?"ok  ":"FAIL",t);if(!r)bad=1;}while(0)
static void ev(int t,int c,int v){struct input_event e={0};e.type=t;e.code=c;e.value=v;if(write(fake,&e,sizeof e)<0)perror("write");}
static void ax(int c,int lo,int hi,int v){ioctl(fake,UI_SET_ABSBIT,c);struct uinput_abs_setup a={.code=c,.absinfo={.value=v,.minimum=lo,.maximum=hi}};ioctl(fake,UI_ABS_SETUP,&a);}
static void*ff(void*x){while(1){struct pollfd p={fake,POLLIN,0};if(poll(&p,1,100)<1)continue;struct input_event e;while(read(fake,&e,sizeof e)==sizeof e){
 if(e.type==EV_UINPUT&&e.code==UI_FF_UPLOAD){struct uinput_ff_upload u={.request_id=e.value};ioctl(fake,UI_BEGIN_FF_UPLOAD,&u);strong=u.effect.u.rumble.strong_magnitude;weak=u.effect.u.rumble.weak_magnitude;u.retval=0;ioctl(fake,UI_END_FF_UPLOAD,&u);}
 if(e.type==EV_UINPUT&&e.code==UI_FF_ERASE){struct uinput_ff_erase u={.request_id=e.value};ioctl(fake,UI_BEGIN_FF_ERASE,&u);u.retval=0;ioctl(fake,UI_END_FF_ERASE,&u);}
 if(e.type==EV_FF&&e.code<16)playing=e.value;}}}
static int find(int ven,int pro){char p[64];for(int i=0;i<32;i++){sprintf(p,"/dev/input/event%d",i);int f=open(p,O_RDWR|O_NONBLOCK);if(f<0)continue;struct input_id d;ioctl(f,EVIOCGID,&d);if(d.vendor==ven&&d.product==pro)return f;close(f);}return -1;}
static int got(int f,int t,int c,int v){struct input_event e;int r=0;usleep(60000);while(read(f,&e,sizeof e)==sizeof e)if(e.type==t&&e.code==c&&e.value==v)r=1;return r;}
int main(int n,char**a){setvbuf(stdout,0,_IONBF,0);
 fake=open("/dev/uinput",O_RDWR|O_NONBLOCK);if(fake<0){perror("uinput");return 2;}
 ioctl(fake,UI_SET_EVBIT,EV_KEY);ioctl(fake,UI_SET_EVBIT,EV_ABS);ioctl(fake,UI_SET_EVBIT,EV_FF);ioctl(fake,UI_SET_FFBIT,FF_RUMBLE);
 for(int k=0x130;k<=0x13e;k++)if(k!=0x132&&k!=0x135)ioctl(fake,UI_SET_KEYBIT,k);
 for(int i=0;i<6;i++)ax(i,0,255,(i==2||i==5)?0:128);ax(16,-1,1,0);ax(17,-1,1,0);
 struct uinput_setup s={.id={.bustype=3,.vendor=0x54c,.product=0x9cc,.version=0x8111},.ff_effects_max=16};strcpy(s.name,"Wireless Controller");
 ioctl(fake,UI_DEV_SETUP,&s);if(ioctl(fake,UI_DEV_CREATE)<0){perror("create");return 2;}
 pthread_t t;pthread_create(&t,0,ff,0);usleep(500000);
 int real=find(0x54c,0x9cc);OK(real>=0,"pretended DualShock 4 is there");
 OK(find(0x45e,0x28e)<0,"no virtual controller before NyaPad");
 pid_t pid=fork();if(!pid){execl(a[1],a[1],"--text",NULL);_exit(9);}
 int v=-1;for(int i=0;i<60&&v<0;i++){usleep(100000);v=find(0x45e,0x28e);}OK(v>=0,"NyaPad made a virtual Xbox controller");if(v<0){kill(pid,15);return 1;}
 usleep(300000);struct input_event e;while(read(real,&e,sizeof e)>0);while(read(v,&e,sizeof e)>0);
 ev(EV_KEY,0x130,1);ev(0,0,0);OK(got(v,EV_KEY,0x130,1),"cross arrives as A");
 ev(EV_KEY,0x134,1);ev(0,0,0);OK(got(v,EV_KEY,0x133,1),"square arrives as X");
 ev(EV_ABS,0,255);ev(0,0,0);OK(got(v,EV_ABS,0,32767),"left stick full right");
 ev(EV_ABS,5,255);ev(0,0,0);OK(got(v,EV_ABS,5,255),"R2 full");
 ev(EV_ABS,17,-1);ev(0,0,0);OK(got(v,EV_ABS,17,-1),"d-pad up");
 OK(read(real,&e,sizeof e)<0,"the real one gives other programs nothing");
 struct ff_effect f={.type=FF_RUMBLE,.id=-1,.u.rumble={.strong_magnitude=0xffff,.weak_magnitude=0x4000}};
 OK(ioctl(v,EVIOCSFF,&f)>=0,"game stores a rumble");struct input_event p={.type=EV_FF,.code=f.id,.value=1};write(v,&p,sizeof p);usleep(200000);
 printf("      strong %x weak %x playing %d\n",strong,weak,playing);OK(strong==0xffff&&weak==0x4040&&playing==1,"rumble reaches the real one");
 p.value=0;write(v,&p,sizeof p);usleep(200000);OK(strong==0&&weak==0&&playing==0,"rumble stops");
 if(n>2){kill(pid,9);usleep(300000);}else{kill(pid,15);int st;waitpid(pid,&st,0);OK(WIFEXITED(st)&&WEXITSTATUS(st)==0,"NyaPad ends cleanly");}
 usleep(200000);OK(find(0x45e,0x28e)<0,"virtual controller is gone");
 ev(EV_KEY,0x130,0);ev(0,0,0);OK(got(real,EV_KEY,0x130,0),"the real one works for everybody again");
 return bad;}
