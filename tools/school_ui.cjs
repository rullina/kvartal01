// Rebuild the fictional school computer UI with node and @napi-rs/canvas.
const {createCanvas}=require('@napi-rs/canvas'), fs=require('fs');
const path='assets/satire/';
const c=createCanvas(980,700), g=c.getContext('2d');
function box(x,y,w,h,col,r=0){g.fillStyle=col;g.beginPath();g.roundRect(x,y,w,h,r);g.fill()}
function label(t,x,y,sz,col,b=false,align='left'){g.font=(b?'bold ':'')+sz+'px "DejaVu Sans"';g.textAlign=align;g.fillStyle=col;g.fillText(t,x,y)}
const pages=[
 ['403','Поиск','Поиск в вашем регионе недоступен.','Попробуйте найти ответ самостоятельно.'],
 ['451','Электронный дневник','Доступ из России ограничен.','Для просмотра оценок обратитесь к соседу.'],
 ['403','Редактор кода','Выполнение кода заблокировано.','Программа «Привет, мир!» вышла за пределы страны.'],
 ['404','Урок информатики','Учебный материал не найден.','Страница с инструкцией по поиску тоже недоступна.'],
 ['403','Техническая поддержка','Обращения из России не принимаются.','Если вы видите эту ошибку, обратитесь в поддержку.'],
 ['451','Библиотека','Книги недоступны в вашем регионе.','Список разрешённых книг тоже заблокирован.'],
 ['403','Повторить попытку','Повторные попытки заблокированы.','Попробуйте ещё раз.']
];
for(const [i,[code,site,line1,line2]] of pages.entries()){
box(0,0,980,700,'#f4f5f7');box(0,0,980,60,'#17355a');label('ШКОЛЬНАЯ СЕТЬ',30,39,23,'#ffffff',true);label('КАБИНЕТ  204    /    '+site,945,39,21,'#dce8ff',false,'right');
box(30,80,920,54,'#e3e8ef',8);label('←     →      ↻     /     '+site,55,116,23,'#4d6482');
box(59,193,100,88,'#c33937',12);box(78,229,62,16,'white',5);label(code,182,276,115,'#b12b30',true);
label('Доступ запрещён',60,362,63,'#162d4a',true);
label(line1,61,434,29,'#23405d',true);label(line2,61,482,26,'#435a74');
box(60,536,330,67,'#225cab',7);label('Повторить попытку',225,579,25,'#ffffff',true,'center');
box(0,650,980,50,'#dce3ec');label('Сеть подключена',36,683,21,'#316158',true);label('Регион    /    Россия',940,683,21,'#29496b',false,'right');
fs.writeFileSync(path+'screen'+i+'.png',c.toBuffer('image/png'));
}
const p=createCanvas(600,1000), a=p.getContext('2d');
a.fillStyle='#122647';a.fillRect(0,0,600,1000);a.strokeStyle='#e6c89b';a.lineWidth=4;a.strokeRect(21,21,558,958);
a.textAlign='center';a.fillStyle='#f7e9cd';a.font='bold 36px "DejaVu Sans"';a.fillText('К А Б И Н Е Т   2 0 3',300,106);
a.fillStyle='#fff';a.font='bold 515px "DejaVu Sans"';a.fillText('Z',300,620);
for(let i=0;i<3;i++){a.fillStyle=['#fff','#3165c9','#ce3940'][i];a.fillRect(101,684+i*16,398,16)}
a.fillStyle='#f7e9cd';a.font='bold 43px "DejaVu Sans"';a.fillText('ГЕОГРАФИЯ',300,843);a.fillText('БЕЗ ГРАНИЦ',300,904);
fs.writeFileSync(path+'banner.png',p.toBuffer('image/png'));
