#![allow(unused, non_snake_case)]
struct Item { Value: i32, _reads: i32 }
impl Item {
    fn get_Prop(&mut self) -> i32 { self._reads += 1; self.Value }
    fn set_Prop(&mut self, value: i32) { self.Value = value; }
    fn Reads(&self) -> i32 { self._reads }
}
fn item(value: i32) -> Option<Box<Item>> { Some(Box::new(Item { Value: value, _reads: 0 })) }
struct Shelf { _items: Box<[Option<Box<Item>>]> }
impl Shelf {
    fn At(&self, i: i32) -> &Option<Box<Item>> { &self._items[i as usize] }
    fn At_mut(&mut self, i: i32) -> &mut Option<Box<Item>> { &mut self._items[i as usize] }
}
fn Renew(slot: &mut Option<Box<Item>>) -> i32 { *slot = item(7); 9 }
fn Run() -> i32 {
    let mut y = item(2);
    let mut x = Box::new(Item { Value: 1, _reads: 0 });
    let mut a: Box<[Option<Box<Item>>]> = Box::new([item(3)]);
    let mut s = Shelf { _items: Box::new([item(4)]) };
    // In the order of C#: the object, the getter, the operand, the setter.
    let r = &mut *x;
    let v = r.get_Prop() + Renew(&mut y);
    r.set_Prop(v);
    let r = a[0].as_mut().unwrap();
    let v = r.get_Prop() + Renew(&mut y);
    r.set_Prop(v);
    let r = s.At_mut(0).as_mut().unwrap();
    let v = r.get_Prop() + Renew(&mut y);
    r.set_Prop(v);
    println!("{}", x.Value);
    println!("{}", a[0].as_ref().unwrap().Value);
    println!("{}", s.At(0).as_ref().unwrap().Value);
    println!("{}", y.as_ref().unwrap().Value);
    return x.Reads() + a[0].as_ref().unwrap().Reads() + s.At(0).as_ref().unwrap().Reads();
}
fn main() { std::process::exit(Run()); }
