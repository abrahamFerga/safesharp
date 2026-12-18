struct Node { value: i32, next: Option<Box<Node>> }

fn remove_all(list: &mut Option<Box<Node>>, value: i32) -> i32 {
    let mut removed = 0;
    let mut slot = list;
    while slot.is_some() {
        if slot.as_ref().unwrap().value == value {
            let node = slot.take().unwrap();
            *slot = node.next;
            removed += 1;
        } else {
            slot = &mut slot.as_mut().unwrap().next;
        }
    }
    removed
}

fn main() {
    let mut list = None;
    for i in 0..9 { list = Some(Box::new(Node { value: i % 3, next: list })); }
    println!("{}", remove_all(&mut list, 1));
    println!("{}", list.is_none());
}
