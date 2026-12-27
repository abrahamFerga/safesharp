#![allow(unused, non_snake_case)]
#[derive(Debug)]
struct Node { Value: i32, Next: Option<Box<Node>> }
fn boxed(value: i32) -> Box<Node> { Box::new(Node { Value: value, Next: None }) }
struct Slot { content: Option<Box<Node>>, Spare: Option<Box<Node>> }
impl Slot {
    fn IsFull(&self) -> bool { self.content.is_some() }
    fn Take(&mut self) -> Result<Box<Node>, String> {
        if self.content.is_none() { return Err("the slot is empty".to_string()); }
        let node = self.content.take().unwrap();
        Ok(node)
    }
    fn Put(&mut self, node: Box<Node>) -> Option<Box<Node>> { let old = self.content.take(); self.content = Some(node); old }
    fn Look(&mut self) -> Option<&mut Box<Node>> { if let Some(some) = &mut self.content { return Some(some); } None }
    fn Raise(&mut self) { if let Some(some) = &mut self.content { some.Value += 1; } }
}
fn main() {
    let mut slot = Box::new(Slot { content: None, Spare: None });
    println!("{} {}", slot.IsFull(), slot.Take().unwrap_err());
    slot.Put(boxed(3));
    slot.Raise();
    slot.Look().unwrap().Value += 10;
    println!("{}", slot.Put(boxed(5)).unwrap().Value);
    let five = slot.Take().unwrap();
    slot.Spare = Some(five);
    if let Some(spare) = &mut slot.Spare { spare.Value += 1; }
    let six = slot.Spare.unwrap();
    slot.Spare = None;
    println!("{} {}", six.Value, slot.Spare.is_some());
}
