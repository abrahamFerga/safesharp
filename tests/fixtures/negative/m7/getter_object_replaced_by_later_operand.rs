#![allow(unused, non_snake_case)]
struct Item { Value: i32, _reads: i32 }
impl Item {
    fn get_Prop(&mut self) -> i32 { self._reads += 1; self.Value }
    fn set_Prop(&mut self, value: i32) { self.Value = value; }
}
fn item(value: i32) -> Option<Box<Item>> { Some(Box::new(Item { Value: value, _reads: 0 })) }
fn Renew(slot: &mut Option<Box<Item>>) -> i32 { *slot = item(7); 9 }
fn Run() -> i32 {
    let mut a: Box<[Option<Box<Item>>]> = Box::new([item(3)]);
    // In the order of C#: the object, the getter, the operand, the setter.
    let r = a[0].as_mut().unwrap();
    let v = r.get_Prop() + Renew(&mut a[0]);
    r.set_Prop(v);
    return a[0].as_ref().unwrap().Value;
}
fn main() { std::process::exit(Run()); }
